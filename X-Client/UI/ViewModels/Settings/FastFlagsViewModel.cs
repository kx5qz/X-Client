using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

namespace XClient.UI.ViewModels.Settings
{
    public class FastFlagsViewModel : NotifyPropertyChangedViewModel
    {
        public event EventHandler? FlagsReplaced;

        #region Profiles

        private static string? _lastProfile;

        private string? _selectedProfile = _lastProfile;
        private string _newProfileName = "";

        public IReadOnlyList<string> Profiles { get; private set; } = FlagProfiles.GetNames();

        public bool HasProfiles => Profiles.Count > 0;

        public bool IsProfileSelected => SelectedProfile is not null;

        public string? SelectedProfile
        {
            get => Profiles.Contains(_selectedProfile) ? _selectedProfile : null;
            set
            {
                _selectedProfile = _lastProfile = value;
                OnPropertyChanged(nameof(IsProfileSelected));
            }
        }

        public string NewProfileName
        {
            get => _newProfileName;
            set
            {
                _newProfileName = value;
                OnPropertyChanged(nameof(CanSaveProfile));
            }
        }

        public bool CanSaveProfile => FlagProfiles.IsNameValid(NewProfileName.Trim());

        public ICommand LoadProfileCommand => new RelayCommand(() => ChangeProfiles(() =>
        {
            FlagProfiles.Load(SelectedProfile!);
            FlagsReplaced?.Invoke(this, EventArgs.Empty);
        }));

        public ICommand DeleteProfileCommand => new RelayCommand(() =>
        {
            var result = Frontend.ShowMessageBox(String.Format(Strings.Menu_FastFlags_Profiles_ConfirmDelete, SelectedProfile), MessageBoxImage.Question, MessageBoxButton.YesNo);

            if (result == MessageBoxResult.Yes)
                ChangeProfiles(() => FlagProfiles.Delete(SelectedProfile!));
        });

        public ICommand SaveProfileCommand => new RelayCommand(() =>
        {
            string name = NewProfileName.Trim();

            if (Profiles.Contains(name, StringComparer.OrdinalIgnoreCase)
                && Frontend.ShowMessageBox(String.Format(Strings.Menu_FastFlags_Profiles_ConfirmReplace, name), MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            ChangeProfiles(() =>
            {
                FlagProfiles.Save(name);

                _lastProfile = name;
                NewProfileName = "";
            });
        });

        private void ChangeProfiles(Action change)
        {
            try
            {
                change();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                App.Logger.WriteException("FastFlagsViewModel::ChangeProfiles", ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_FastFlags_Profiles_Failed, ex.Message), MessageBoxImage.Error);
            }

            string? picked = _lastProfile;

            Profiles = FlagProfiles.GetNames();
            OnPropertyChanged(nameof(Profiles));
            OnPropertyChanged(nameof(HasProfiles));

            SelectedProfile = picked;
            OnPropertyChanged(nameof(SelectedProfile));
            OnPropertyChanged(nameof(NewProfileName));
        }

        #endregion

        public bool UseFastFlagManager
        {
            get => App.Settings.Prop.UseFastFlagManager;
            set
            {
                App.Settings.Prop.UseFastFlagManager = value;
                OnPropertyChanged(nameof(FlagsOff));
            }
        }

        public bool FlagsOff => !UseFastFlagManager;

        public ICommand RemoveAllCommand => new RelayCommand(() =>
        {
            if (Frontend.ShowMessageBox(Strings.Menu_FastFlags_RemoveAll_Confirm, MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            App.FastFlags.Prop.Clear();
            FlagsReplaced?.Invoke(this, EventArgs.Empty);
        });
    }
}
