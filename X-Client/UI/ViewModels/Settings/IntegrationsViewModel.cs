using XClient.Integrations;
using XClient.UI.Elements.Controls;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace XClient.UI.ViewModels.Settings
{
    public class IntegrationsViewModel : NotifyPropertyChangedViewModel
    {
        public ICommand AddIntegrationCommand => new RelayCommand(AddIntegration);

        public ICommand DeleteIntegrationCommand => new RelayCommand(DeleteIntegration);

        public ICommand BrowseIntegrationLocationCommand => new RelayCommand(BrowseIntegrationLocation);

        public ICommand BrowseMatchaLocationCommand => new RelayCommand(BrowseMatchaLocation);

        public string MatchaLocation
        {
            get => App.Settings.Prop.MatchaLocation;
            set => App.Settings.Prop.MatchaLocation = value;
        }

        private void AddIntegration()
        {
            CustomIntegrations.Add(new CustomIntegration()
            {
                Name = Strings.Menu_Integrations_Custom_NewIntegration
            });

            SelectedCustomIntegrationIndex = CustomIntegrations.Count - 1;

            OnPropertyChanged(nameof(SelectedCustomIntegrationIndex));
            OnPropertyChanged(nameof(IsCustomIntegrationSelected));
        }

        private void DeleteIntegration()
        {
            if (SelectedCustomIntegration is null)
                return;

            CustomIntegrations.Remove(SelectedCustomIntegration);

            if (CustomIntegrations.Count > 0)
            {
                SelectedCustomIntegrationIndex = CustomIntegrations.Count - 1;
                OnPropertyChanged(nameof(SelectedCustomIntegrationIndex));
            }

            OnPropertyChanged(nameof(IsCustomIntegrationSelected));
        }

        private void BrowseMatchaLocation()
        {
            var dialog = new OpenFileDialog
            {
                Filter = $"{Strings.Menu_AllFiles}|*.*"
            };

            if (dialog.ShowDialog() != true)
                return;

            MatchaLocation = dialog.FileName;
            OnPropertyChanged(nameof(MatchaLocation));
        }

        private void BrowseIntegrationLocation()
        {
            if (SelectedCustomIntegration is null)
                return;

            var dialog = new OpenFileDialog
            {
                Filter = $"{Strings.Menu_AllFiles}|*.*"
            };

            if (dialog.ShowDialog() != true)
                return;

            SelectedCustomIntegration.Name = dialog.SafeFileName;
            SelectedCustomIntegration.Location = dialog.FileName;
            OnPropertyChanged(nameof(SelectedCustomIntegration));
        }

        public bool AutoRejoin
        {
            get => App.Settings.Prop.AutoRejoin;
            set => App.Settings.Prop.AutoRejoin = value;
        }

        public bool TrackPlaytime
        {
            get => App.Settings.Prop.TrackPlaytime;
            set => App.Settings.Prop.TrackPlaytime = value;
        }

        public string PlaytimeSummary { get; } = GetPlaytimeSummary(PlaytimeTracker.GetGames());

        public Visibility PlaytimeSummaryVisibility => PlaytimeSummary.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        public static string GetPlaytimeSummary(IReadOnlyList<GamePlaytime> games)
        {
            var most = games.Where(x => x.Name.Length > 0).Take(3).Select(x => $"{x.Name} ({PlaytimeTracker.Format(TimeSpan.FromSeconds(x.Seconds))})").ToList();

            if (most.Count == 0)
                return "";

            return String.Format(Strings.Menu_Integrations_Playtime_Summary, PlaytimeTracker.Format(TimeSpan.FromSeconds(games.Sum(x => x.Seconds))), String.Join(", ", most));
        }

        public bool ShowServerDetailsEnabled
        {
            get => App.Settings.Prop.ShowServerDetails;
            set => App.Settings.Prop.ShowServerDetails = value;
        }

        public ObservableCollection<CustomIntegration> CustomIntegrations
        {
            get => App.Settings.Prop.CustomIntegrations;
            set => App.Settings.Prop.CustomIntegrations = value;
        }

        public CustomIntegration? SelectedCustomIntegration { get; set; }
        public int SelectedCustomIntegrationIndex { get; set; }
        public bool IsCustomIntegrationSelected => SelectedCustomIntegration is not null;
    }
}
