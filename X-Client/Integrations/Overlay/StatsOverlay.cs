using System.Windows;
using System.Windows.Threading;

using XClient.UI.Elements.Overlay;

namespace XClient.Integrations.Overlay
{
    public sealed class StatsOverlay : IDisposable
    {
        private const string LOG_IDENT_CLASS = "StatsOverlay";

        private static readonly TimeSpan ReadInterval = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan FollowInterval = TimeSpan.FromMilliseconds(250);

        private readonly int _processId;

        private readonly CancellationTokenSource _cancellation = new();
        private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;

        private FrameCounter? _frameCounter;
        private OverlayWindow? _window;
        private DispatcherTimer? _followTimer;
        private bool _disposed;

        public StatsOverlay(int processId)
        {
            _processId = processId;

            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        }

        public void Start()
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::Start";

            App.Logger.WriteLine(LOG_IDENT, "Starting overlay");

            _dispatcher.Invoke(() =>
            {
                _window = new OverlayWindow();

                _followTimer = new DispatcherTimer(FollowInterval, DispatcherPriority.Background, (_, _) => _window.Follow(_processId, App.Settings.Prop.OverlayPosition), _dispatcher);
                _followTimer.Start();
            });

            Task.Run(ReadStats);
        }

        private async Task ReadStats()
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::ReadStats";

            try
            {
                bool canCountFrames = false;

                if (App.Settings.Prop.OverlayShowFps)
                {
                    if (FrameCounter.HasAccess())
                    {
                        _frameCounter = new FrameCounter(_processId);
                        canCountFrames = _frameCounter.Start();
                    }
                    else
                    {
                        App.Logger.WriteLine(LOG_IDENT, "No permission to count frames, leaving out FPS");
                    }
                }

                using var monitor = new HardwareMonitor(_processId);

                while (!_cancellation.IsCancellationRequested)
                {
                    var rows = OverlayWindow.BuildRows(monitor.Read(), _frameCounter?.GetFps(), canCountFrames, App.Settings.Prop);

                    await _dispatcher.InvokeAsync(() => _window?.SetRows(rows));
                    await Task.Delay(ReadInterval, _cancellation.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void OnProcessExit(object? sender, EventArgs e) => Dispose();

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;

            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;

            _cancellation.Cancel();
            _frameCounter?.Dispose();

            _dispatcher.BeginInvoke(() =>
            {
                _followTimer?.Stop();
                _window?.Close();
            });
        }
    }
}
