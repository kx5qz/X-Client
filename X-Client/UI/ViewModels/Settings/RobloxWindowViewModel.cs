using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Wpf.Ui.Common.Interfaces;

namespace XClient.UI.ViewModels.Settings
{
    public class RobloxWindowViewModel : NotifyPropertyChangedViewModel, INavigationAware
    {
        public GlobalSettingsViewModel InGame { get; } = new();

        public IReadOnlyList<RobloxIconEntry> RobloxIcons { get; private set; } = GetIcons();

        public ICommand BrowseCustomRobloxIconLocationCommand => new RelayCommand(BrowseCustomRobloxIconLocation);

        private static List<RobloxIconEntry> GetIcons() => RobloxIconEx.Selections.Select(x => new RobloxIconEntry { IconType = x }).ToList();

        public bool VulkanFullscreenAllowed => App.Settings.Prop.EnableWindowManipulation && (App.FastFlags.GetPreset("Rendering.Mode.Vulkan") ?? "False").Equals("True", StringComparison.OrdinalIgnoreCase);

        public void OnNavigatedTo()
        {
            OnPropertyChanged(nameof(VulkanFullscreenAllowed));
            OnPropertyChanged(nameof(EnableFakeBorderlessFullscreen));
        }

        public void OnNavigatedFrom() { }

        public bool EnableWindowManipulation
        {
            get => App.Settings.Prop.EnableWindowManipulation;
            set
            {
                App.Settings.Prop.EnableWindowManipulation = value;

                if (!value)
                    EnableFakeBorderlessFullscreen = false;

                OnPropertyChanged(nameof(EnableWindowManipulation));
                OnPropertyChanged(nameof(VulkanFullscreenAllowed));
                OnPropertyChanged(nameof(EnableFakeBorderlessFullscreen));
            }
        }

        public bool EnableFakeBorderlessFullscreen
        {
            get => App.Settings.Prop.FakeBorderlessFullscreen;
            set => App.Settings.Prop.FakeBorderlessFullscreen = VulkanFullscreenAllowed && value;
        }

        public bool ShowGameInTitle
        {
            get => App.Settings.Prop.ShowGameInTitle;
            set => App.Settings.Prop.ShowGameInTitle = value;
        }

        public bool ShowGameAsIcon
        {
            get => App.Settings.Prop.ShowGameAsIcon;
            set => App.Settings.Prop.ShowGameAsIcon = value;
        }

        public string CustomRobloxIconLocation
        {
            get => App.Settings.Prop.RobloxIconCustomLocation;
            set
            {
                if (String.IsNullOrEmpty(value))
                {
                    if (App.Settings.Prop.RobloxIcon == RobloxIcon.IconCustom)
                        App.Settings.Prop.RobloxIcon = RobloxIcon.IconDefault;
                } else
                {
                    App.Settings.Prop.RobloxIcon = RobloxIcon.IconCustom;
                }

                App.Settings.Prop.RobloxIconCustomLocation = value;

                RobloxIcons = GetIcons();
                OnPropertyChanged(nameof(RobloxIcons));
                OnPropertyChanged(nameof(RobloxIcon));
            }
        }

        public RobloxIcon RobloxIcon
        {
            get => App.Settings.Prop.RobloxIcon;
            set => App.Settings.Prop.RobloxIcon = value;
        }

        public string WindowTitle
        {
            get => App.Settings.Prop.RobloxTitle;
            set => App.Settings.Prop.RobloxTitle = value;
        }

        private void BrowseCustomRobloxIconLocation()
        {
            var dialog = new OpenFileDialog
            {
                Filter = $"{Strings.Menu_IconFiles}|*.ico"
            };

            if (dialog.ShowDialog() != true)
                return;

            CustomRobloxIconLocation = dialog.FileName;
            OnPropertyChanged(nameof(CustomRobloxIconLocation));
        }
    }
}
