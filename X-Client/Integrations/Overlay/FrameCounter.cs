using System.Runtime.InteropServices;
using System.Security.Principal;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Diagnostics.Etw;

namespace XClient.Integrations.Overlay
{
    public sealed class FrameCounter : IDisposable
    {
        private const string LOG_IDENT_CLASS = "FrameCounter";

        private const string SessionName = "X-Client frame counter";

        private const string PerformanceLogUsersSid = "S-1-5-32-559";

        private static readonly Guid DxgiProvider = new("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9");
        private const ushort DxgiPresent = 42;
        private const ushort DxgiPresentMultiplane = 55;

        private static readonly Guid DxgKernelProvider = new("802ec45a-1e99-4b83-9920-87c98277ba9d");
        private const ushort KernelPresent = 184;

        private const ulong InvalidTrace = ulong.MaxValue;

        private readonly uint _processId;

        private readonly FrameRate _dxgiFrames = new();
        private readonly FrameRate _kernelFrames = new();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private unsafe delegate void EventCallback(EVENT_RECORD* record);

        private readonly EventCallback _callback;

        private CONTROLTRACE_HANDLE _session;
        private ulong _trace = InvalidTrace;
        private Thread? _thread;
        private long _eventCount;
        private bool _running;

        public FrameCounter(int processId)
        {
            _processId = (uint)processId;

            unsafe
            {
                _callback = OnEvent;
            }
        }

        public static bool HasAccess()
        {
            using var identity = WindowsIdentity.GetCurrent();

            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)
                || identity.Groups?.Any(x => x.Value == PerformanceLogUsersSid) == true;
        }

        public static async Task<bool> RequestAccess()
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::RequestAccess";

            using var identity = WindowsIdentity.GetCurrent();

            string command =
                $"try {{ Add-LocalGroupMember -SID '{PerformanceLogUsersSid}' -Member '{identity.User!.Value}' -ErrorAction Stop }} " +
                "catch [Microsoft.PowerShell.Commands.MemberExistsException] { } catch { exit 1 }";

            try
            {
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                    Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {Convert.ToBase64String(Encoding.Unicode.GetBytes(command))}",
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                })!;

                await process.WaitForExitAsync();

                App.Logger.WriteLine(LOG_IDENT, $"Finished with exit code {process.ExitCode}");
                return process.ExitCode == 0;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Not granted: {ex.Message}");
                return false;
            }
        }

        public double? GetFps()
        {
            DateTime now = DateTime.UtcNow;

            return _dxgiFrames.Get(now) ?? _kernelFrames.Get(now);
        }

        public unsafe bool Start()
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::Start";

            StopSession(default);

            byte[] buffer = NewProperties();

            fixed (byte* bytes = buffer)
            fixed (char* name = SessionName)
            {
                CONTROLTRACE_HANDLE session = default;
                var result = PInvoke.StartTrace(&session, name, (EVENT_TRACE_PROPERTIES*)bytes);

                if (result != WIN32_ERROR.ERROR_SUCCESS)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Could not start listening ({result})");
                    return false;
                }

                _session = session;
            }

            _running = true;

            if (!Enable(DxgiProvider, DxgiPresent, DxgiPresentMultiplane) | !Enable(DxgKernelProvider, KernelPresent))
                App.Logger.WriteLine(LOG_IDENT, "Not every kind of frame can be counted");

            return Listen(SessionName, null);
        }

        private unsafe bool Listen(string? session, string? file)
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::Listen";
            const uint PROCESS_TRACE_MODE_REAL_TIME = 0x00000100;
            const uint PROCESS_TRACE_MODE_EVENT_RECORD = 0x10000000;

            fixed (char* sessionName = session)
            fixed (char* fileName = file)
            {
                var logFile = new EVENT_TRACE_LOGFILE
                {
                    LoggerName = sessionName,
                    LogFileName = fileName,
                    ProcessTraceMode = PROCESS_TRACE_MODE_EVENT_RECORD | (file is null ? PROCESS_TRACE_MODE_REAL_TIME : 0),
                    EventRecordCallback = Marshal.GetFunctionPointerForDelegate(_callback)
                };

                _trace = OpenTrace(ref logFile);
            }

            if (_trace == InvalidTrace)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not open the session ({Marshal.GetLastWin32Error()})");
                Dispose();
                return false;
            }

            _thread = new Thread(() =>
            {
                uint result = ProcessTrace(new[] { _trace }, 1, IntPtr.Zero, IntPtr.Zero);
                App.Logger.WriteLine(LOG_IDENT, $"Stopped listening after {_eventCount} events ({result})");
            })
            { IsBackground = true, Name = SessionName };

            _thread.Start();

            return true;
        }

        private unsafe bool Enable(Guid provider, params ushort[] eventIds)
        {
            int size = 4 + eventIds.Length * sizeof(ushort);
            byte* filter = stackalloc byte[size];
            filter[0] = 1;
            filter[1] = 0;
            *(ushort*)(filter + 2) = (ushort)eventIds.Length;

            for (int i = 0; i < eventIds.Length; i++)
                *(ushort*)(filter + 4 + i * sizeof(ushort)) = eventIds[i];

            var descriptor = new EVENT_FILTER_DESCRIPTOR
            {
                Ptr = (ulong)filter,
                Size = (uint)size,
                Type = PInvoke.EVENT_FILTER_TYPE_EVENT_ID
            };

            var parameters = new ENABLE_TRACE_PARAMETERS
            {
                Version = PInvoke.ENABLE_TRACE_PARAMETERS_VERSION_2,
                EnableFilterDesc = &descriptor,
                FilterDescCount = 1
            };

            const uint EVENT_CONTROL_CODE_ENABLE_PROVIDER = 1;
            const byte TRACE_LEVEL_INFORMATION = 4;

            var result = PInvoke.EnableTraceEx2(_session, &provider, EVENT_CONTROL_CODE_ENABLE_PROVIDER, TRACE_LEVEL_INFORMATION, 0, 0, 0, &parameters);

            if (result != WIN32_ERROR.ERROR_SUCCESS)
                App.Logger.WriteLine($"{LOG_IDENT_CLASS}::Enable", $"Could not enable {provider} ({result})");

            return result == WIN32_ERROR.ERROR_SUCCESS;
        }

        private unsafe void OnEvent(EVENT_RECORD* record)
        {
            _eventCount++;

            if (record->EventHeader.ProcessId != _processId)
                return;

            ushort id = record->EventHeader.EventDescriptor.Id;
            Guid provider = record->EventHeader.ProviderId;
            var time = DateTime.FromFileTimeUtc(record->EventHeader.TimeStamp);

            if (provider == DxgiProvider && id is DxgiPresent or DxgiPresentMultiplane)
                _dxgiFrames.Add(time);
            else if (provider == DxgKernelProvider && id == KernelPresent)
                _kernelFrames.Add(time);
        }

        private static unsafe byte[] NewProperties()
        {
            int structSize = sizeof(EVENT_TRACE_PROPERTIES);
            byte[] buffer = new byte[structSize + (SessionName.Length + 1) * sizeof(char)];

            fixed (byte* bytes = buffer)
            {
                var properties = (EVENT_TRACE_PROPERTIES*)bytes;
                properties->Wnode.BufferSize = (uint)buffer.Length;
                properties->Wnode.Flags = PInvoke.WNODE_FLAG_TRACED_GUID;
                properties->Wnode.ClientContext = 1;
                properties->LogFileMode = PInvoke.EVENT_TRACE_REAL_TIME_MODE;
                properties->FlushTimer = 1;
                properties->LoggerNameOffset = (uint)structSize;
            }

            return buffer;
        }

        private static unsafe void StopSession(CONTROLTRACE_HANDLE session)
        {
            byte[] buffer = NewProperties();

            fixed (byte* bytes = buffer)
            fixed (char* name = SessionName)
                PInvoke.ControlTrace(session, name, (EVENT_TRACE_PROPERTIES*)bytes, EVENT_TRACE_CONTROL.EVENT_TRACE_CONTROL_STOP);
        }

        public void Dispose()
        {
            if (!_running)
                return;

            _running = false;
            StopSession(_session);

            if (_trace != InvalidTrace)
                CloseTrace(_trace);
        }

        [StructLayout(LayoutKind.Explicit, Size = 448)]
        private unsafe struct EVENT_TRACE_LOGFILE
        {
            [FieldOffset(0)] public char* LogFileName;
            [FieldOffset(8)] public char* LoggerName;
            [FieldOffset(28)] public uint ProcessTraceMode;
            [FieldOffset(424)] public IntPtr EventRecordCallback;
        }

        [DllImport("advapi32.dll", EntryPoint = "OpenTraceW", SetLastError = true)]
        private static extern ulong OpenTrace(ref EVENT_TRACE_LOGFILE logFile);

        [DllImport("advapi32.dll")]
        private static extern uint ProcessTrace(ulong[] traces, uint count, IntPtr startTime, IntPtr endTime);

        [DllImport("advapi32.dll")]
        private static extern uint CloseTrace(ulong trace);
    }

    public class FrameRate
    {
        private static readonly TimeSpan Window = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

        private readonly Queue<DateTime> _frames = new();
        private DateTime _last;

        public void Add(DateTime time)
        {
            lock (_frames)
            {
                if (time > _last)
                    _last = time;

                _frames.Enqueue(time);

                while (_last - _frames.Peek() > Window)
                    _frames.Dequeue();
            }
        }

        public double? Get(DateTime now)
        {
            lock (_frames)
            {
                if (_frames.Count < 2 || now - _last > Timeout)
                    return null;

                double seconds = (_last - _frames.Min()).TotalSeconds;

                return seconds > 0 ? (_frames.Count - 1) / seconds : null;
            }
        }
    }
}
