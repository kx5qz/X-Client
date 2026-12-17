using System.Windows;
using System.Windows.Input;
using XClient.Integrations;
using CommunityToolkit.Mvvm.Input;

namespace XClient.UI.ViewModels.ContextMenu
{
    internal class ServerInformationViewModel : NotifyPropertyChangedViewModel
    {
        private readonly ActivityWatcher _activityWatcher;

        public string InstanceId => _activityWatcher.Data.JobId;

        public string ServerType => _activityWatcher.Data.ServerType.ToTranslatedString();

        public string ServerLocation { get; private set; } = Strings.Common_Loading;

        public string ServerUptime { get; private set; } = Strings.Common_Loading;

        public Visibility ServerLocationVisibility => App.Settings.Prop.ShowServerDetails ? Visibility.Visible : Visibility.Collapsed;
        public Visibility ServerUptimeVisibility => App.Settings.Prop.ShowServerDetails ? Visibility.Visible : Visibility.Collapsed;

        public ICommand CopyInstanceIdCommand => new RelayCommand(CopyInstanceId);

        public ServerInformationViewModel(Watcher watcher)
        {
            _activityWatcher = watcher.ActivityWatcher!;

            if (ServerLocationVisibility == Visibility.Visible)
                QueryServerLocation();

            if (ServerUptimeVisibility == Visibility.Visible)
                QueryServerUptime();
        }

        public async void QueryServerLocation()
        {
            string? location = await _activityWatcher.Data.QueryServerLocation();

            if (String.IsNullOrEmpty(location))
                ServerLocation = Strings.Common_NotAvailable;
            else
                ServerLocation = location;

            OnPropertyChanged(nameof(ServerLocation));
        }

        public void QueryServerUptime()
        {
            DateTime? serverTime = _activityWatcher.Data.StartTime;

            ServerUptime = serverTime is null ? Strings.Common_NotAvailable : Time.FormatTimeSpan(DateTime.UtcNow - serverTime.Value);

            OnPropertyChanged(nameof(ServerUptime));
        }

        private void CopyInstanceId() => Utilities.CopyToClipboard(InstanceId);
    }
}
