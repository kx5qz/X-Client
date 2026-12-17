using Microsoft.Win32.SafeHandles;

using Windows.Win32;
using Windows.Win32.System.Threading;

using XClient.AppData;
using XClient.Integrations;
using XClient.Integrations.Overlay;

namespace XClient
{
    public class Watcher : IDisposable
    {
        private readonly InterProcessLock _lock = new("Watcher");

        private readonly WatcherData? _watcherData;
        
        private readonly NotifyIconWrapper? _notifyIcon;

        public readonly ActivityWatcher? ActivityWatcher;

        public readonly WindowManipulation? WindowManipulation;

        public readonly ResolutionManager? ResolutionManager;

        public readonly StatsOverlay? StatsOverlay;

        public readonly DiscordRichPresence? RichPresence;

        public readonly PlaytimeTracker? PlaytimeTracker;

        private volatile string? _rejoinLink;

        public Watcher()
        {
            const string LOG_IDENT = "Watcher";


            if (!_lock.IsAcquired)
            {
                App.Logger.WriteLine(LOG_IDENT, "Watcher instance already exists");
                return;
            }

            string? watcherDataArg = App.LaunchSettings.WatcherFlag.Data;

            if (String.IsNullOrEmpty(watcherDataArg))
            {
#if DEBUG
                string path = new RobloxPlayerData().ExecutablePath;
                if (!File.Exists(path))
                    throw new ApplicationException("Roblox isn't installed");

                using var gameClientProcess = Process.Start(path);

                while (gameClientProcess.MainWindowHandle == IntPtr.Zero)
                    Thread.Sleep(100);

                _watcherData = new() { ProcessId = gameClientProcess.Id, Handle = gameClientProcess.MainWindowHandle.ToInt64() };
#else
                throw new Exception("Watcher data not specified");
#endif
            }
            else
            {
                _watcherData = JsonSerializer.Deserialize<WatcherData>(Encoding.UTF8.GetString(Convert.FromBase64String(watcherDataArg)));
            }

            if (_watcherData is null)
                throw new Exception("Watcher data is invalid");

            if (App.Settings.Prop.EnableWindowManipulation && _watcherData.Handle != 0)
                WindowManipulation = new(_watcherData.Handle, _watcherData.ProcessId);

            if (ResolutionManager.IsConfigured && _watcherData.Handle != 0)
                ResolutionManager = new(_watcherData.Handle, _watcherData.ProcessId);

            ActivityWatcher = new(_watcherData.LogFile) { PrivateServer = _watcherData.PrivateServer };

            StatsOverlay = new(_watcherData.ProcessId, new PerformanceRecorder(ActivityWatcher));

            if (App.Settings.Prop.TrackPlaytime)
                PlaytimeTracker = new(ActivityWatcher);

            if (App.Settings.Prop.AutoRejoin)
                ActivityWatcher.OnConnectionLost += (_, data) => Task.Run(() => Rejoin(data));

            if (WindowManipulation is not null && (App.Settings.Prop.ShowGameInTitle || App.Settings.Prop.ShowGameAsIcon))
            {
                ActivityWatcher.OnGameJoin += (_, _) => Task.Run(() => WindowManipulation.ShowGame(ActivityWatcher));
                ActivityWatcher.OnGameLeave += (_, _) => WindowManipulation.HideGame();
            }

            if (App.Settings.Prop.UseDisableAppPatch)
            {
                ActivityWatcher.OnAppClose += delegate
                {
                    App.Logger.WriteLine(LOG_IDENT, "Received desktop app exit, closing Roblox");
                    using var process = Process.GetProcessById(_watcherData.ProcessId);
                    process.CloseMainWindow();
                };
            }

            if (App.Settings.Prop.UseDiscordRichPresence && !App.State.Prop.WatcherRunning)
            {
                App.Logger.WriteLine(LOG_IDENT, "Running rpc");
                RichPresence = new(ActivityWatcher);
            }

            _notifyIcon = new(this);
        }

        public void KillRobloxProcess() => CloseProcess(_watcherData!.ProcessId, true);

        public void CloseProcess(int pid, bool force = false)
        {
            const string LOG_IDENT = "Watcher::CloseProcess";

            try
            {
                using var process = Process.GetProcessById(pid);

                App.Logger.WriteLine(LOG_IDENT, $"Killing process '{process.ProcessName}' (pid={pid}, force={force})");

                if (process.HasExited)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"PID {pid} has already exited");
                    return;
                }

                if (force)
                    process.Kill();
                else
                    process.CloseMainWindow();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"PID {pid} could not be closed");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private async Task Rejoin(ActivityData lost)
        {
            const string LOG_IDENT = "Watcher::Rejoin";

            if (_rejoinLink is not null || DateTime.Now - lost.TimeJoined < TimeSpan.FromMinutes(1))
                return;

            string? link = lost.GetRejoinLink();

            if (link is null)
            {
                App.Logger.WriteLine(LOG_IDENT, "Can't get back into this private server");
                return;
            }

            App.Logger.WriteLine(LOG_IDENT, "Connection was lost, rejoining soon");

            for (int attempt = 0; attempt < 60; attempt++)
            {
                await Task.Delay(attempt == 0 ? 5000 : 10000);

                if (ActivityWatcher!.Data != lost && ActivityWatcher.Data.PlaceId != 0)
                    return;

                if (!await IsRobloxReachable())
                    continue;

                _rejoinLink = link;
                KillRobloxProcess();
                return;
            }

            App.Logger.WriteLine(LOG_IDENT, "Gave up, there's still no internet");
        }

        private static async Task<bool> IsRobloxReachable()
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                using var response = await App.HttpClient.GetAsync("https://clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer", timeout.Token);

                return response.IsSuccessStatusCode;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static async Task CloseCrashHandler()
        {
            const string LOG_IDENT = "Watcher::CloseCrashHandler";

            await Task.Delay(TimeSpan.FromSeconds(20));

            foreach (var process in Process.GetProcessesByName("RobloxCrashHandler"))
            {
                try
                {
                    process.Kill();
                    App.Logger.WriteLine(LOG_IDENT, $"Closed the crash handler (PID {process.Id})");
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Couldn't close the crash handler: {ex.Message}");
                }
                finally
                {
                    process.Dispose();
                }
            }
        }

        private static async Task WaitForExit(int processId)
        {
            const string LOG_IDENT = "Watcher::WaitForExit";

            using SafeFileHandle process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_SYNCHRONIZE, false, (uint)processId);

            if (process.IsInvalid)
            {
                App.Logger.WriteLine(LOG_IDENT, "Can't wait for Roblox directly, checking for it every second instead");

                while (Utilities.GetProcessesSafe().Any(x => x.Id == processId))
                    await Task.Delay(1000);

                return;
            }

            using var exited = new ManualResetEvent(false);
            exited.SafeWaitHandle = new SafeWaitHandle(process.DangerousGetHandle(), false);

            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var registration = ThreadPool.RegisterWaitForSingleObject(exited, (_, _) => completion.TrySetResult(), null, Timeout.Infinite, true);

            await completion.Task;
            registration.Unregister(null);
        }

        public async Task Run()
        {
            if (!_lock.IsAcquired || _watcherData is null)
                return;

            ActivityWatcher?.Start();
            WindowManipulation?.Start();
            ResolutionManager?.Start();
            StatsOverlay?.Start();

            if (App.Settings.Prop.CloseCrashHandler)
                _ = CloseCrashHandler();

            await WaitForExit(_watcherData.ProcessId);

            StatsOverlay?.Dispose();
            ResolutionManager?.Dispose();
            PlaytimeTracker?.Dispose();

            AppStorageManager.Apply();

            if (_watcherData.AutoclosePids is not null)
            {
                foreach (int pid in _watcherData.AutoclosePids)
                    CloseProcess(pid);
            }

            if (App.LaunchSettings.TestModeFlag.Active)
                Process.Start(Paths.Process, "-settings -testmode");
            else if (_rejoinLink is not null)
                Process.Start(Paths.Process, $"-player \"{_rejoinLink}\"");
        }

        public void Dispose()
        {
            App.Logger.WriteLine("Watcher::Dispose", "Disposing Watcher");

            StatsOverlay?.Dispose();
            ResolutionManager?.Dispose();
            PlaytimeTracker?.Dispose();
            _notifyIcon?.Dispose();
            RichPresence?.Dispose();

            App.State.Prop.WatcherRunning = false;

            GC.SuppressFinalize(this);
        }
    }
}
