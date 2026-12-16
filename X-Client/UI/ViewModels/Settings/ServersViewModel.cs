using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using XClient.Integrations;
using XClient.Models.APIs.RoValra;

namespace XClient.UI.ViewModels.Settings
{
    public record ServerEntry(string Location, string Age, ICommand JoinCommand);

    public class ServersViewModel : NotifyPropertyChangedViewModel
    {
        private const int MaxServers = 25;

        private static readonly ServerRegion AnyRegion = new("", "", Strings.Menu_Servers_Region_Any);

        private bool _finding;
        private bool _regionsLoaded;
        private ServerRegion _selectedRegion = AnyRegion;

        public string GameLink { get; set; } = "";

        public IReadOnlyList<ServerRegion> Regions { get; private set; } = new[] { AnyRegion };

        public ServerRegion? SelectedRegion
        {
            get => _selectedRegion;
            set
            {
                if (value is null || value == _selectedRegion)
                    return;

                _selectedRegion = value;
                App.State.Prop.ServerRegion = value == AnyRegion ? "" : value.Name;
            }
        }

        public IReadOnlyList<ServerEntry> Servers { get; private set; } = Array.Empty<ServerEntry>();

        public string Status { get; private set; } = "";

        public bool CanFind => !_finding;

        public ICommand FindCommand => new AsyncRelayCommand(Find);

        public async Task LoadRegions()
        {
            const string LOG_IDENT = "ServersViewModel::LoadRegions";

            if (_regionsLoaded)
                return;

            _regionsLoaded = true;

            try
            {
                SetRegions(await ServerFinder.GetRegions());
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Couldn't get the regions");
                App.Logger.WriteException(LOG_IDENT, ex);

                _regionsLoaded = false;
                SetStatus(Strings.Menu_Servers_Failed);
            }
        }

        private void SetRegions(IEnumerable<ServerRegion> regions)
        {
            Regions = regions.Prepend(AnyRegion).ToList();

            if (_selectedRegion == AnyRegion)
                _selectedRegion = Regions.FirstOrDefault(x => x.Name == App.State.Prop.ServerRegion) ?? AnyRegion;

            OnPropertyChanged(nameof(Regions));
            OnPropertyChanged(nameof(SelectedRegion));
        }

        public async Task Find()
        {
            const string LOG_IDENT = "ServersViewModel::Find";

            if (_finding)
                return;

            long? placeId = GameShortcut.ParsePlaceId(GameLink);

            if (placeId is null)
            {
                SetServers(Array.Empty<ServerEntry>());
                SetStatus(Strings.Menu_Shortcuts_Game_InvalidLink);
                return;
            }

            SetFinding(true);
            SetStatus(Strings.Menu_Servers_Finding);

            try
            {
                var servers = await ServerFinder.GetServers(placeId.Value, _selectedRegion == AnyRegion ? null : _selectedRegion);

                SetServers(servers.Take(MaxServers).Select(x => CreateEntry(placeId.Value, x)).ToList());
                SetStatus(servers.Count == 0 ? Strings.Menu_Servers_None : Strings.Menu_Servers_Found);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Couldn't get the servers");
                App.Logger.WriteException(LOG_IDENT, ex);

                SetServers(Array.Empty<ServerEntry>());
                SetStatus(Strings.Menu_Servers_Failed);
            }
            finally
            {
                SetFinding(false);
            }
        }

        private static ServerEntry CreateEntry(long placeId, RoValraServer server)
        {
            TimeSpan age = DateTime.UtcNow - server.FirstSeen.ToUniversalTime();

            return new(
                ServerFinder.GetName(server.City, server.Country),
                String.Format(Strings.Menu_Servers_Age, PlaytimeTracker.Format(age < TimeSpan.Zero ? TimeSpan.Zero : age)),
                new RelayCommand(() => Process.Start(Paths.Process, $"-player \"{ServerFinder.GetJoinLink(placeId, server.ServerId)}\"")));
        }

        private void SetServers(IReadOnlyList<ServerEntry> servers)
        {
            Servers = servers;
            OnPropertyChanged(nameof(Servers));
        }

        private void SetStatus(string status)
        {
            Status = status;
            OnPropertyChanged(nameof(Status));
        }

        private void SetFinding(bool finding)
        {
            _finding = finding;
            OnPropertyChanged(nameof(CanFind));
        }
    }
}
