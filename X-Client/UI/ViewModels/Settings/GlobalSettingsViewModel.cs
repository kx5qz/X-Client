using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using XClient.Enums.GBSPresets;

namespace XClient.UI.ViewModels.Settings
{
    public class GlobalSettingsViewModel : NotifyPropertyChangedViewModel
    {
        public bool ReadOnly
        {
            get => App.GlobalSettings.GetReadOnly();
            set => App.GlobalSettings.SetReadOnly(value);
        }

        public int FramerateCap
        {
            get
            {
                if (int.TryParse(App.GlobalSettings.GetPreset("Rendering.FramerateCap"), out int framerate))
                {
                    if (framerate < 1)
                        return 60;
                    else
                        return framerate;
                }
                else
                    return 60;
            }
            set
            {
                if (value < 1)
                    value = -1;
                
                App.GlobalSettings.SetPreset("Rendering.FramerateCap", value);

                OnPropertyChanged(nameof(FramerateCap));
                OnPropertyChanged(nameof(CanRaiseFramerateCap));
                OnPropertyChanged(nameof(FramerateCapTitle));
            }
        }

        private readonly int _refreshRate = Displays.GetHighestRefreshRate();

        public bool CanRaiseFramerateCap => HasFramerateCap && FramerateCap < _refreshRate;

        public string FramerateCapTitle => string.Format(Strings.Menu_Graphics_FpsLimit_Title, FramerateCap);

        public string FramerateCapDescription => string.Format(Strings.Menu_Graphics_FpsLimit_Description, _refreshRate);

        public string RaiseFramerateCapText => string.Format(Strings.Menu_Graphics_FpsLimit_Raise, _refreshRate);

        public ICommand RaiseFramerateCapCommand => new RelayCommand(() => FramerateCap = _refreshRate);

        public string UITransparency
        {
            get => App.GlobalSettings.GetPreset("UI.Transparency")!;
            set
            {
                App.GlobalSettings.SetPreset("UI.Transparency", value.Length >= 3 ? value[..3] : value);

                OnPropertyChanged(nameof(UITransparency));
            }
        }

        public string GraphicsQuality
        {
            get => App.GlobalSettings.GetPreset("Rendering.SavedQualityLevel")!;
            set
            {
                App.GlobalSettings.SetPreset("Rendering.SavedQualityLevel", value);

                OnPropertyChanged(nameof(GraphicsQuality));
                OnPropertyChanged(nameof(GraphicsQualityName));
            }
        }

        public string GraphicsQualityName => GraphicsQuality == "0" ? Strings.Menu_GBSEditor_GraphicsQuality_Auto : GraphicsQuality;

        public bool ReducedMotion
        {
            get => App.GlobalSettings.GetPreset("UI.ReducedMotion")?.ToLower() == "true";
            set => App.GlobalSettings.SetPreset("UI.ReducedMotion", value);
        }

        public bool HasFramerateCap => App.GlobalSettings.HasPreset("Rendering.FramerateCap");
        public bool HasGraphicsQuality => App.GlobalSettings.HasPreset("Rendering.SavedQualityLevel");
        public bool HasWindowSettings => App.GlobalSettings.HasPreset("Rendering.Fullscreen");
        public bool HasStartMaximized => App.GlobalSettings.HasPreset("Rendering.StartMaximized");
        public bool HasPerformanceStats => App.GlobalSettings.HasPreset("UI.PerformanceStats");
        public bool HasMasterVolume => App.GlobalSettings.HasPreset("User.MasterVolume");

        public bool Fullscreen
        {
            get => GetBool("Rendering.Fullscreen");
            set => SetBool("Rendering.Fullscreen", value);
        }

        public bool StartMaximized
        {
            get => GetBool("Rendering.StartMaximized");
            set => SetBool("Rendering.StartMaximized", value);
        }

        public bool PerformanceStats
        {
            get => GetBool("UI.PerformanceStats");
            set => SetBool("UI.PerformanceStats", value);
        }

        public int MasterVolume
        {
            get => float.TryParse(App.GlobalSettings.GetPreset("User.MasterVolume"), NumberStyles.Float, CultureInfo.InvariantCulture, out float volume)
                ? (int)Math.Round(Math.Clamp(volume, 0, 1) * 100)
                : 100;
            set
            {
                if (value == MasterVolume)
                    return;

                App.GlobalSettings.SetPreset("User.MasterVolume", (value / 100f).ToString(CultureInfo.InvariantCulture));
                OnPropertyChanged(nameof(MasterVolume));
            }
        }

        private static bool GetBool(string preset) => App.GlobalSettings.GetPreset(preset)?.ToLowerInvariant() == "true";

        private static void SetBool(string preset, bool value) => App.GlobalSettings.SetPreset(preset, value ? "true" : "false");

        public IReadOnlyDictionary<FontSize, string?> FontSizes => GlobalSettingsManager.FontSizes;
        public FontSize SelectedFontSize
        {
            get => FontSizes.FirstOrDefault(x => x.Value == App.GlobalSettings.GetPreset("UI.FontSize")).Key;
            set => App.GlobalSettings.SetPreset("UI.FontSize", FontSizes[value]);
        }

        public string MouseSensitivity
        {
            get => App.GlobalSettings.GetPreset("User.MouseSensitivity")!;
            set => App.GlobalSettings.SetPreset("User.MouseSensitivity", value);
        }

        public string VREnabled
        {
            get => App.GlobalSettings.GetPreset("User.VREnabled")!;
            set => App.GlobalSettings.SetPreset("User.VREnabled", value);
        }
    }
}