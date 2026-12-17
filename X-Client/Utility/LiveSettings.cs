namespace XClient.Utility
{
    public sealed class LiveSettings
    {
        private DateTime _lastWrite;

        public Settings Current { get; private set; } = App.Settings.Prop;

        public bool Refresh()
        {
            const string LOG_IDENT = "LiveSettings::Refresh";

            string location = App.Settings.FileLocation;
            DateTime lastWrite = File.GetLastWriteTimeUtc(location);

            if (lastWrite == _lastWrite || !File.Exists(location))
                return false;

            try
            {
                string contents = File.ReadAllText(location);

                _lastWrite = lastWrite;
                Current = JsonSerializer.Deserialize<Settings>(contents) ?? Current;

                return true;
            }
            catch (IOException ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Can't read the settings right now, trying again soon: {ex.Message}");
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or JsonException)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Keeping the settings from before: {ex.Message}");
                _lastWrite = lastWrite;
            }

            return false;
        }
    }
}
