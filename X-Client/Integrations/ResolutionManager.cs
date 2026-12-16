using System.Drawing;

using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

using Screen = System.Windows.Forms.Screen;

namespace XClient.Integrations
{
    public class ResolutionManager : IDisposable
    {
        private const string LOG_IDENT_CLASS = "ResolutionManager";

        private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

        private static readonly TimeSpan WindowSettleTime = TimeSpan.FromSeconds(3);

        private readonly HWND _hWnd;
        private readonly uint _processId;

        private readonly int _width;
        private readonly int _height;
        private readonly ResolutionMode _mode;
        private readonly bool _restoreWhenUnfocused;

        private readonly CancellationTokenSource _cancellation = new();
        private readonly object _lock = new();

        private string? _switchedDevice;
        private bool _disposed;

        public static bool IsConfigured => App.Settings.Prop.RobloxWidth > 0 && App.Settings.Prop.RobloxHeight > 0;

        public ResolutionManager(long windowHandle, int processId)
        {
            _hWnd = (HWND)(IntPtr)windowHandle;
            _processId = (uint)processId;

            _width = App.Settings.Prop.RobloxWidth;
            _height = App.Settings.Prop.RobloxHeight;
            _mode = App.Settings.Prop.ResolutionMode;
            _restoreWhenUnfocused = App.Settings.Prop.RestoreResolutionWhenUnfocused;

            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        }

        public void Start() => Task.Run(Run);

        private async Task Run()
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::Run";

            App.Logger.WriteLine(LOG_IDENT, $"Running Roblox at {_width}x{_height} ({_mode})");

            try
            {
                if (_mode == ResolutionMode.Window)
                {
                    ResizeWindow(_hWnd, _width, _height);
                    await Task.Delay(WindowSettleTime, _cancellation.Token);
                    ResizeWindow(_hWnd, _width, _height);
                    return;
                }

                if (!_restoreWhenUnfocused)
                {
                    SwitchMonitor();
                    return;
                }

                while (true)
                {
                    bool focused = IsFocused();

                    if (focused && _switchedDevice is null)
                    {
                        if (!SwitchMonitor())
                            return;
                    }
                    else if (!focused && _switchedDevice is not null)
                    {
                        RestoreMonitor();
                    }

                    await Task.Delay(PollInterval, _cancellation.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private unsafe bool IsFocused()
        {
            uint processId = 0;
            PInvoke.GetWindowThreadProcessId(PInvoke.GetForegroundWindow(), &processId);
            return processId == _processId;
        }

        private bool SwitchMonitor()
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::SwitchMonitor";

            lock (_lock)
            {
                if (_disposed)
                    return false;

                string device = Screen.FromHandle(_hWnd).DeviceName;
                var current = Displays.GetCurrentMode(device);

                if (current is null)
                    return false;

                if (current.Width == _width && current.Height == _height)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"{device} is already at {_width}x{_height}");
                    return false;
                }

                var target = Displays.FindMode(Displays.GetModes(device), _width, _height, current.RefreshRate);

                if (target is null)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"{device} doesn't support {_width}x{_height}");
                    return false;
                }

                bool switched = false;

                KeepCoveringMonitor(_hWnd, () => switched = Displays.TrySet(device, target));

                if (!switched)
                    return false;

                _switchedDevice = device;
                App.Logger.WriteLine(LOG_IDENT, $"Switched {device} from {current} to {target}");

                return true;
            }
        }

        private void RestoreMonitor()
        {
            lock (_lock)
            {
                if (_switchedDevice is null)
                    return;

                string device = _switchedDevice;
                _switchedDevice = null;

                KeepCoveringMonitor(_hWnd, () => Displays.Restore(device));

                App.Logger.WriteLine($"{LOG_IDENT_CLASS}::RestoreMonitor", $"Switched {device} back");
            }
        }

        public static void KeepCoveringMonitor(long windowHandle, Action changeResolution) =>
            KeepCoveringMonitor((HWND)(IntPtr)windowHandle, changeResolution);

        private static void KeepCoveringMonitor(HWND hWnd, Action changeResolution)
        {
            using var _ = new RealPixels();

            bool covering = false;
            Rectangle before = default;
            RECT window = default;

            if (PInvoke.IsWindow(hWnd) && !PInvoke.IsIconic(hWnd) && !PInvoke.IsZoomed(hWnd) && PInvoke.GetWindowRect(hWnd, out window))
            {
                before = Screen.FromHandle(hWnd).Bounds;
                covering = window.left <= before.Left && window.top <= before.Top && window.right >= before.Right && window.bottom >= before.Bottom;
            }

            changeResolution();

            if (!covering)
                return;

            Rectangle after = Screen.FromHandle(hWnd).Bounds;

            PInvoke.SetWindowPos(
                hWnd, HWND.Null,
                after.Left, after.Top,
                after.Width + (window.right - window.left - before.Width),
                after.Height + (window.bottom - window.top - before.Height),
                SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        }

        public static bool ResizeWindow(long windowHandle, int width, int height) =>
            ResizeWindow((HWND)(IntPtr)windowHandle, width, height);

        private static bool ResizeWindow(HWND hWnd, int width, int height)
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::ResizeWindow";
            const int WS_CAPTION = 0x00C00000;

            using var _ = new RealPixels();

            if (!PInvoke.IsWindow(hWnd))
                return false;

            if ((PInvoke.GetWindowLong(hWnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE) & WS_CAPTION) != WS_CAPTION)
            {
                App.Logger.WriteLine(LOG_IDENT, "Roblox is in full screen, leaving its size alone");
                return false;
            }

            if (PInvoke.IsZoomed(hWnd))
                PInvoke.ShowWindow(hWnd, SHOW_WINDOW_CMD.SW_RESTORE);

            if (!PInvoke.GetWindowRect(hWnd, out RECT window) || !PInvoke.GetClientRect(hWnd, out RECT client))
                return false;

            if (client.right == width && client.bottom == height)
                return true;

            Rectangle area = Screen.FromHandle(hWnd).WorkingArea;

            int outerWidth = Math.Min(width + (window.right - window.left - client.right), area.Width);
            int outerHeight = Math.Min(height + (window.bottom - window.top - client.bottom), area.Height);

            return PInvoke.SetWindowPos(
                hWnd, HWND.Null,
                area.Left + (area.Width - outerWidth) / 2,
                area.Top + (area.Height - outerHeight) / 2,
                outerWidth, outerHeight,
                SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        }

        private void OnProcessExit(object? sender, EventArgs e) => Dispose();

        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed)
                    return;

                _disposed = true;
                _cancellation.Cancel();

                RestoreMonitor();
            }

            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;

            GC.SuppressFinalize(this);
        }
    }
}
