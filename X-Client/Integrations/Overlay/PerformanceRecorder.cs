namespace XClient.Integrations.Overlay
{
    public sealed class PerformanceRecorder : IDisposable
    {
        private const string LOG_IDENT_CLASS = "PerformanceRecorder";

        private const int MostSessions = 100;

        private static readonly TimeSpan ShortestSession = TimeSpan.FromSeconds(40);

        private static readonly TimeSpan LoadingTime = TimeSpan.FromSeconds(15);

        private readonly ActivityWatcher _activityWatcher;

        private readonly string _preset = GraphicsPreset.GetCurrentId();

        private readonly object _lock = new();

        private PerformanceSession? _session;
        private FrameHistogram _frames = new();
        private DateTime _countFrom;

        public PerformanceRecorder(ActivityWatcher activityWatcher)
        {
            _activityWatcher = activityWatcher;

            _activityWatcher.OnGameJoin += OnGameJoin;
            _activityWatcher.OnGameLeave += OnGameLeave;
        }

        private static JsonManager<PerformanceHistory> Read()
        {
            var history = new JsonManager<PerformanceHistory>();

            if (File.Exists(history.FileLocation))
                history.Load();

            return history;
        }

        public static List<PerformanceSession> GetSessions() => Read().Prop.Sessions.AsEnumerable().Reverse().ToList();

        public static void Clear() => new JsonManager<PerformanceHistory>().Save();

        public void Add(IReadOnlyList<double> frameTimes, (int Width, int Height) size, DateTime now)
        {
            lock (_lock)
            {
                if (_session is null || now < _countFrom)
                    return;

                (_session.Width, _session.Height) = size;

                foreach (double time in frameTimes)
                    _frames.Add(time);
            }
        }

        private void OnGameJoin(object? sender, EventArgs e) => Begin(_activityWatcher.Data.UniverseId, DateTime.UtcNow);

        private void OnGameLeave(object? sender, EventArgs e) => Finish();

        public void Begin(long universeId, DateTime now)
        {
            if (universeId == 0)
                return;

            var session = new PerformanceSession { UniverseId = universeId, Date = now.ToLocalTime(), Preset = _preset };

            lock (_lock)
            {
                Finish();

                _session = session;
                _frames = new();
                _countFrom = now + LoadingTime;
            }

            _ = FindName(session);
        }

        private static async Task FindName(PerformanceSession session)
        {
            try
            {
                session.Name = (await UniverseDetails.Get(session.UniverseId)).Data.Name;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine($"{LOG_IDENT_CLASS}::FindName", "Couldn't get the name of the game");
                App.Logger.WriteException($"{LOG_IDENT_CLASS}::FindName", ex);
            }
        }

        private void Finish()
        {
            lock (_lock)
            {
                var session = _session;
                _session = null;

                if (session is null)
                    return;

                if (_frames.Seconds < ShortestSession.TotalSeconds)
                {
                    App.Logger.WriteLine($"{LOG_IDENT_CLASS}::Finish", $"Only counted {_frames.Seconds:0} seconds of the game, leaving it out of the history");
                    return;
                }

                session.Seconds = (long)_frames.Seconds;
                session.AverageFps = Math.Round(_frames.AverageFps, 1);
                session.OnePercentLow = Math.Round(_frames.GetLow(0.01), 1);
                session.PointOnePercentLow = Math.Round(_frames.GetLow(0.001), 1);

                App.Logger.WriteLine($"{LOG_IDENT_CLASS}::Finish", $"{session.AverageFps} FPS on average, {session.OnePercentLow} for the slowest 1%, over {session.Seconds} seconds");

                var history = Read();

                history.Prop.Sessions.Add(session);
                history.Prop.Sessions.RemoveRange(0, Math.Max(0, history.Prop.Sessions.Count - MostSessions));
                history.Save();
            }
        }

        public void Dispose()
        {
            _activityWatcher.OnGameJoin -= OnGameJoin;
            _activityWatcher.OnGameLeave -= OnGameLeave;

            Finish();
        }
    }
}
