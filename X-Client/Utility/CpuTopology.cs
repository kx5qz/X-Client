using System.Runtime.InteropServices;

namespace XClient.Utility
{
    public record CpuCore(ulong Threads, int Performance);

    public static class CpuTopology
    {
        private static IReadOnlyList<CpuCore>? _cores;

        public static IReadOnlyList<CpuCore> Cores => _cores ??= ReadCores();

        public static bool HasMultipleThreadsPerCore => Cores.Any(x => FirstThread(x.Threads) != x.Threads);

        public static ulong? GetAffinity(IReadOnlyList<CpuCore> cores, int coreCount, bool oneThreadPerCore)
        {
            if (cores.Count == 0)
                return null;

            int count = coreCount <= 0 ? cores.Count : Math.Min(coreCount, cores.Count);

            ulong all = cores.Aggregate(0UL, (mask, core) => mask | core.Threads);
            ulong chosen = cores.Take(count).Aggregate(0UL, (mask, core) => mask | (oneThreadPerCore ? FirstThread(core.Threads) : core.Threads));

            return chosen == 0 || chosen == all ? null : chosen;
        }

        private static ulong FirstThread(ulong threads) => threads & (~threads + 1);

        private static IReadOnlyList<CpuCore> ReadCores()
        {
            const int RelationProcessorCore = 0;

            var cores = new List<CpuCore>();

            uint size = 0;
            GetLogicalProcessorInformationEx(RelationProcessorCore, IntPtr.Zero, ref size);

            if (size == 0)
                return cores;

            IntPtr buffer = Marshal.AllocHGlobal((int)size);

            try
            {
                if (!GetLogicalProcessorInformationEx(RelationProcessorCore, buffer, ref size))
                    return cores;

                for (int offset = 0; offset < size; offset += Marshal.ReadInt32(buffer, offset + 4))
                {
                    int performance = Marshal.ReadByte(buffer, offset + 9);
                    ulong threads = (ulong)Marshal.ReadInt64(buffer, offset + 32);
                    short group = Marshal.ReadInt16(buffer, offset + 40);

                    if (group == 0)
                        cores.Add(new CpuCore(threads, performance));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            return cores.OrderByDescending(x => x.Performance).ToList();
        }

        [DllImport("kernel32.dll")]
        private static extern bool GetLogicalProcessorInformationEx(int relationship, IntPtr buffer, ref uint size);
    }
}
