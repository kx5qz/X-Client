using System.Windows;
using System.Windows.Threading;

using Windows.Win32.Foundation;

using XClient.UI.Elements.Overlay;

namespace XClient.Integrations.Overlay
{
    public sealed class StatsOverlay : IDisposable
    {
        private const string LOG_IDENT_CLASS = "StatsOverlay";

        private static readonly TimeSpan UpdateInterval = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan IdleInterval = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan FollowInterval = TimeSpan.FromMilliseconds(250);

        private const int UpdatesPerHardwareReading = 2;

        private readonly int _processId;
        private readonly PerformanceRecorder _recorder;

        private readonly LiveSettings _settings = new();
        private readonly CancellationTokenSource _cancellation = new();
        private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;

        private readonly object _frameCounterLock = new();
        private FrameCounter? _frameCounter;
        private bool _canCountFrames = FrameCounter.HasAccess();

        private OverlayWindow? _window;
        private DispatcherTimer? _followTimer;

        private volatile bool _shown = App.Settings.Prop.ShowOverlay;
        private volatile bool _disposed;

        public StatsOverlay(int processId, PerformanceRecorder recorder)
        {
            _processId = processId;
            _recorder = recorder;

            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        }

        public bool Shown
        {
            get => _shown;
            set
            {
                _shown = value;
                _dispatcher.BeginInvoke(UpdateWindow);
            }
        }

        public void Start()
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::Start";

            if (!_canCountFrames)
                App.Logger.WriteLine(LOG_IDENT, "No permission to count frames, leaving out FPS");

            Task.Run(Run);
        }

        private async Task Run()
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::Run";

            HardwareMonitor? monitor = null;
            HardwareStats? hardware = null;
            bool wasFocused = false;

            try
            {
                for (int update = 0; !_cancellation.IsCancellationRequested; update++)
                {
                    RefreshSettings();

                    Settings settings = _settings.Current;
                    FrameCounter? counter = GetFrameCounter(settings.RecordPerformance || (_shown && OverlayContent.NeedsFrames(settings)));

                    HWND game = GameWindow.GetFocused(_processId);
                    bool focused = game != default;
                    bool visible = focused && _shown;

                    if (counter is not null)
                    {
                        if (focused && !wasFocused)
                            counter.Restart();

                        var frameTimes = counter.Take();

                        if (focused && settings.RecordPerformance)
                            _recorder.Add(frameTimes, GameWindow.GetSize(game), DateTime.UtcNow);
                    }

                    wasFocused = focused;

                    if (visible)
                    {
                        if (!OverlayContent.NeedsHardware(settings))
                            hardware = null;
                        else if (hardware is null || update % UpdatesPerHardwareReading == 0)
                            hardware = (monitor ??= new HardwareMonitor(_processId)).Read();

                        var content = OverlayContent.Build(settings, hardware, counter?.Read(), counter is not null);

                        await _dispatcher.InvokeAsync(() => _window?.Update(content, settings.OverlaySize, settings.OverlayOpacity));
                    }

                    counter?.Flush();

                    await Task.Delay(visible || counter is not null ? UpdateInterval : IdleInterval, _cancellation.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);

                Dispose();
            }
            finally
            {
                monitor?.Dispose();
            }
        }

        private void RefreshSettings()
        {
            bool wasEnabled = _settings.Current.ShowOverlay;

            if (_settings.Refresh() && _settings.Current.ShowOverlay != wasEnabled)
                _shown = _settings.Current.ShowOverlay;

            if ((_window is not null) != NeedsWindow)
                _dispatcher.Invoke(UpdateWindow);
        }

        private FrameCounter? GetFrameCounter(bool needed)
        {
            lock (_frameCounterLock)
            {
                if (_disposed || !needed)
                {
                    _frameCounter?.Dispose();
                    _frameCounter = null;
                }
                else if (_frameCounter is null && _canCountFrames)
                {
                    var counter = new FrameCounter(_processId);

                    if (counter.Start())
                        _frameCounter = counter;
                    else
                        _canCountFrames = false;
                }

                return _frameCounter;
            }
        }

        #region Window

        private bool NeedsWindow => !_disposed && (_shown || UsesShortcut);

        private bool UsesShortcut => _settings.Current.ShowOverlay && _settings.Current.OverlayShortcut;

        private void UpdateWindow()
        {
            if (NeedsWindow && _window is null)
            {
                _window = new OverlayWindow();
                _window.ShortcutPressed += (_, _) => Shown = !Shown;

                _followTimer = new DispatcherTimer(FollowInterval, DispatcherPriority.Background, (_, _) => UpdateWindow(), _dispatcher);
            }
            else if (!NeedsWindow && _window is not null)
            {
                _followTimer!.Stop();
                _window.Close();
                _window = null;
            }

            _window?.Follow(GameWindow.GetFocused(_processId), _shown, _settings.Current.OverlayPosition, UsesShortcut);
        }

        #endregion

        private void OnProcessExit(object? sender, EventArgs e) => Dispose();

        public void Dispose()
        {
            lock (_frameCounterLock)
            {
                if (_disposed)
                    return;

                _disposed = true;
            }

            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;

            _cancellation.Cancel();
            GetFrameCounter(false);

            _recorder.Dispose();

            _dispatcher.BeginInvoke(UpdateWindow);
        }
    }
}
