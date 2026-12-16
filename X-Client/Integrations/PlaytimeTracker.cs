namespace XClient.Integrations
{
    public sealed class PlaytimeTracker : IDisposable
    {
        private readonly ActivityWatcher _activityWatcher;

        private readonly object _lock = new();

        private long _universeId;
        private string _name = "";
        private DateTime _joined;
        private long _secondsBefore;

        public PlaytimeTracker(ActivityWatcher activityWatcher)
        {
            _activityWatcher = activityWatcher;

            _activityWatcher.OnGameJoin += OnGameJoin;
            _activityWatcher.OnGameLeave += OnGameLeave;
        }

        private static JsonManager<Playtime> Read()
        {
            var playtime = new JsonManager<Playtime>();

            if (File.Exists(playtime.FileLocation))
                playtime.Load();

            return playtime;
        }

        public static List<GamePlaytime> GetGames() => Read().Prop.Games.Values.OrderByDescending(x => x.Seconds).ToList();

        public (TimeSpan Now, TimeSpan Total)? GetCurrent()
        {
            lock (_lock)
            {
                if (_universeId == 0)
                    return null;

                TimeSpan now = DateTime.Now - _joined;
                return (now, now + TimeSpan.FromSeconds(_secondsBefore));
            }
        }

        public static string Format(TimeSpan time) => time.TotalHours >= 1
            ? String.Format(Strings.Common_Duration_Hours, (int)time.TotalHours, time.Minutes)
            : String.Format(Strings.Common_Duration_Minutes, (int)time.TotalMinutes);

        private void OnGameJoin(object? sender, EventArgs e)
        {
            long universeId = _activityWatcher.Data.UniverseId;

            if (universeId == 0)
                return;

            lock (_lock)
            {
                Finish();

                Read().Prop.Games.TryGetValue(universeId, out GamePlaytime? known);

                _universeId = universeId;
                _joined = _activityWatcher.Data.TimeJoined;
                _name = known?.Name ?? "";
                _secondsBefore = known?.Seconds ?? 0;
            }

            _ = FindName(universeId);
        }

        private async Task FindName(long universeId)
        {
            try
            {
                if (UniverseDetails.LoadFromCache(universeId) is null)
                    await UniverseDetails.FetchSingle(universeId);

                string name = UniverseDetails.LoadFromCache(universeId)!.Data.Name;

                lock (_lock)
                {
                    if (_universeId == universeId)
                        _name = name;
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("PlaytimeTracker::FindName", "Couldn't get the name of the game");
                App.Logger.WriteException("PlaytimeTracker::FindName", ex);
            }
        }

        private void OnGameLeave(object? sender, EventArgs e) => Finish();

        private void Finish()
        {
            lock (_lock)
            {
                if (_universeId == 0)
                    return;

                var playtime = Read();

                if (!playtime.Prop.Games.TryGetValue(_universeId, out GamePlaytime? game))
                    game = playtime.Prop.Games[_universeId] = new();

                if (_name.Length > 0)
                    game.Name = _name;

                game.Seconds += Math.Max(0, (long)(DateTime.Now - _joined).TotalSeconds);
                game.LastPlayed = DateTime.Now;

                _universeId = 0;

                playtime.Save();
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
