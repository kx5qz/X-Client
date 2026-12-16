using System.Runtime.InteropServices;

namespace XClient.Integrations.Overlay
{
    public record HardwareStats(double? CpuUsage, double? CpuTemperature, double? CoresUsed, int CoreCount, double? GpuUsage, double? GpuTemperature);

    public sealed class HardwareMonitor : IDisposable
    {
        private const string LOG_IDENT_CLASS = "HardwareMonitor";

        private readonly int _processId;
        private readonly int _coreCount = Math.Max(CpuTopology.Cores.Count, 1);

        private readonly IntPtr _query;
        private readonly IntPtr _gpuCounter;

        private (long Idle, long Total)? _lastSystem;
        private (long Busy, long Time)? _lastProcess;

        private string? _adapter;

        public HardwareMonitor(int processId)
        {
            _processId = processId;

            if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0
                || PdhAddEnglishCounter(_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _gpuCounter) != 0)
                App.Logger.WriteLine(LOG_IDENT_CLASS, "GPU usage isn't available");
            else
                PdhCollectQueryData(_query);
        }

        public HardwareStats Read()
        {
            double? gpuUsage = ReadGpuUsage();

            return new HardwareStats(
                ReadCpuUsage(),
                Overlay.CpuTemperature.Read()?.Temperature,
                ReadCoresUsed(),
                _coreCount,
                gpuUsage,
                _adapter is null ? null : ReadGpuTemperature(_adapter));
        }

        private double? ReadCpuUsage()
        {
            if (!GetSystemTimes(out long idle, out long kernel, out long user))
                return null;

            var now = (Idle: idle, Total: kernel + user);
            var last = _lastSystem;
            _lastSystem = now;

            if (last is null || now.Total <= last.Value.Total)
                return null;

            double idleShare = (double)(now.Idle - last.Value.Idle) / (now.Total - last.Value.Total);
            return Math.Clamp((1 - idleShare) * 100, 0, 100);
        }

        private double? ReadCoresUsed()
        {
            long? busy = GetProcessorTime(_processId);

            if (busy is null)
                return null;

            var now = (Busy: busy.Value, Time: Stopwatch.GetTimestamp());
            var last = _lastProcess;
            _lastProcess = now;

            if (last is null)
                return null;

            double elapsed = (double)(now.Time - last.Value.Time) / Stopwatch.Frequency * TimeSpan.TicksPerSecond;
            return elapsed <= 0 ? null : Math.Clamp((now.Busy - last.Value.Busy) / elapsed, 0, _coreCount);
        }

        private double? ReadGpuUsage()
        {
            if (_gpuCounter == IntPtr.Zero || PdhCollectQueryData(_query) != 0)
                return null;

            var usage = new List<(string Instance, double Value)>();

            uint size = 0;
            PdhGetFormattedCounterArray(_gpuCounter, PDH_FMT_DOUBLE, ref size, out _, IntPtr.Zero);

            if (size == 0)
                return null;

            IntPtr buffer = Marshal.AllocHGlobal((int)size);

            try
            {
                if (PdhGetFormattedCounterArray(_gpuCounter, PDH_FMT_DOUBLE, ref size, out uint count, buffer) != 0)
                    return null;

                int itemSize = Marshal.SizeOf<PDH_ITEM>();

                for (int i = 0; i < count; i++)
                {
                    var item = Marshal.PtrToStructure<PDH_ITEM>(buffer + i * itemSize);

                    if (item.Status is 0 or 1 && Marshal.PtrToStringUni(item.Name) is string name)
                        usage.Add((name, item.Value));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            var gpu = SummarizeGpu(usage, _processId, _adapter);

            if (gpu is null)
                return null;

            _adapter = gpu.Value.Adapter;
            return gpu.Value.Usage;
        }

        public static (string Adapter, double Usage)? SummarizeGpu(IEnumerable<(string Instance, double Value)> usage, int processId, string? previousAdapter)
        {
            var engines = usage
                .Select(x => (Match: Regex.Match(x.Instance, @"^pid_(\d+)_luid_(0x[0-9a-f]+_0x[0-9a-f]+)_phys_\d+_eng_(\d+)", RegexOptions.IgnoreCase), x.Value))
                .Where(x => x.Match.Success)
                .Select(x => (ProcessId: x.Match.Groups[1].Value, Adapter: x.Match.Groups[2].Value.ToLowerInvariant(), Engine: x.Match.Groups[3].Value, x.Value))
                .ToList();

            if (engines.Count == 0)
                return null;

            string adapter = engines
                .GroupBy(x => x.Adapter)
                .OrderByDescending(x => x.Where(y => y.ProcessId == processId.ToString()).Sum(y => y.Value))
                .ThenByDescending(x => x.Key == previousAdapter)
                .ThenByDescending(x => x.Sum(y => y.Value))
                .First().Key;

            double busiest = engines
                .Where(x => x.Adapter == adapter)
                .GroupBy(x => x.Engine)
                .Max(x => x.Sum(y => y.Value));

            return (adapter, Math.Clamp(busiest, 0, 100));
        }

        private static double? ReadGpuTemperature(string adapter)
        {
            string[] parts = adapter.Split('_');
            var open = new D3DKMT_OPENADAPTERFROMLUID { High = Convert.ToInt32(parts[0], 16), Low = Convert.ToUInt32(parts[1], 16) };

            if (D3DKMTOpenAdapterFromLuid(ref open) != 0)
                return null;

            IntPtr data = Marshal.AllocHGlobal(Marshal.SizeOf<D3DKMT_ADAPTER_PERFDATA>());

            try
            {
                Marshal.StructureToPtr(new D3DKMT_ADAPTER_PERFDATA(), data, false);

                var info = new D3DKMT_QUERYADAPTERINFO
                {
                    Adapter = open.Adapter,
                    Type = KMTQAITYPE_ADAPTERPERFDATA,
                    Data = data,
                    DataSize = (uint)Marshal.SizeOf<D3DKMT_ADAPTER_PERFDATA>()
                };

                if (D3DKMTQueryAdapterInfo(ref info) != 0)
                    return null;

                uint temperature = Marshal.PtrToStructure<D3DKMT_ADAPTER_PERFDATA>(data).Temperature;
                return temperature == 0 ? null : temperature / 10.0;
            }
            finally
            {
                Marshal.FreeHGlobal(data);
                D3DKMTCloseAdapter(ref open.Adapter);
            }
        }

        private static long? GetProcessorTime(int processId)
        {
            const int SystemProcessInformation = 5;
            const int STATUS_INFO_LENGTH_MISMATCH = unchecked((int)0xC0000004);

            int size = 1 << 20;

            while (true)
            {
                IntPtr buffer = Marshal.AllocHGlobal(size);

                try
                {
                    int status = NtQuerySystemInformation(SystemProcessInformation, buffer, size, out int needed);

                    if (status == STATUS_INFO_LENGTH_MISMATCH)
                    {
                        size = Math.Max(needed, size) + (1 << 16);
                        continue;
                    }

                    if (status != 0)
                        return null;

                    for (IntPtr entry = buffer; ; entry += Marshal.ReadInt32(entry))
                    {
                        if (Marshal.ReadInt64(entry, 80) == processId)
                            return Marshal.ReadInt64(entry, 40) + Marshal.ReadInt64(entry, 48);

                        if (Marshal.ReadInt32(entry) == 0)
                            return null;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }

        public void Dispose()
        {
            if (_query != IntPtr.Zero)
                PdhCloseQuery(_query);
        }

        #region Windows APIs

        private const uint PDH_FMT_DOUBLE = 0x200;
        private const int KMTQAITYPE_ADAPTERPERFDATA = 62;

        [StructLayout(LayoutKind.Sequential)]
        private struct PDH_ITEM
        {
            public IntPtr Name;
            public uint Status;
            public double Value;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DKMT_OPENADAPTERFROMLUID
        {
            public uint Low;
            public int High;
            public uint Adapter;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DKMT_QUERYADAPTERINFO
        {
            public uint Adapter;
            public int Type;
            public IntPtr Data;
            public uint DataSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DKMT_ADAPTER_PERFDATA
        {
            public uint PhysicalAdapterIndex;
            public ulong MemoryFrequency;
            public ulong MaxMemoryFrequency;
            public ulong MaxMemoryFrequencyOC;
            public ulong MemoryBandwidth;
            public ulong PCIEBandwidth;
            public uint FanRPM;
            public uint Power;
            public uint Temperature;
            public byte PowerStateOverride;
        }

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
        private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

        [DllImport("pdh.dll")]
        private static extern uint PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
        private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr buffer);

        [DllImport("pdh.dll")]
        private static extern uint PdhCloseQuery(IntPtr query);

        [DllImport("gdi32.dll")]
        private static extern int D3DKMTOpenAdapterFromLuid(ref D3DKMT_OPENADAPTERFROMLUID data);

        [DllImport("gdi32.dll")]
        private static extern int D3DKMTQueryAdapterInfo(ref D3DKMT_QUERYADAPTERINFO data);

        [DllImport("gdi32.dll")]
        private static extern int D3DKMTCloseAdapter(ref uint adapter);

        [DllImport("kernel32.dll")]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(int type, IntPtr buffer, int size, out int needed);

        #endregion
    }
}
