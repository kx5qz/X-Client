using DiscordRPC;
using System.Collections.ObjectModel;

namespace XClient.Models.Persistable
{
    public class Settings
    {
        public BootstrapperStyle BootstrapperStyle { get; set; } = BootstrapperStyle.FluentAeroDialog;
        public BootstrapperIcon BootstrapperIcon { get; set; } = BootstrapperIcon.IconDefault;
        public string BootstrapperTitle { get; set; } = App.ProjectName;
        public string BootstrapperIconCustomLocation { get; set; } = "";
        public RobloxIcon RobloxIcon { get; set; } = RobloxIcon.IconDefault;
        public string RobloxTitle { get; set; } = "Roblox";
        public string RobloxIconCustomLocation { get; set; } = "";
        public Theme Theme { get; set; } = Theme.Default;
        public bool UseWindowsAccent { get; set; } = false;
        public string AccentColor { get; set; } = "";
        public string BackgroundImage { get; set; } = "";
        public int BackgroundImageOpacity { get; set; } = 30;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool DeveloperMode { get; set; } = false;
        public bool UseAcrylicBackground { get; set; } = false;
        public byte AcrylicBackgroundOpacity { get; set; } = 165;
        public bool ForceLocalData { get; set; } = false;
        public bool ConfirmLaunches { get; set; } = true;
        public bool EnableRobloxBackgroundApp { get; set; } = false;
        public RobloxTheme RobloxTheme { get; set; } = RobloxTheme.Default;
        public string Locale { get; set; } = "nil";
        public bool ForceRobloxLanguage { get; set; } = false;
        public bool UseFastFlagManager { get; set; } = true;
        public bool WPFSoftwareRender { get; set; } = false;
        public bool EnableAnalytics { get; set; } = false;
        public string Channel { get; set; } = RobloxInterfaces.Deployment.DefaultChannel;
        public string RobloxDomain { get; set; } = RobloxInterfaces.Deployment.DefaultRobloxDomain;
        public ChannelChangeMode ChannelChangeMode { get; set; } = ChannelChangeMode.Automatic;
        public DistributorType DistributorType { get; set; } = DistributorType.Global;
        public string? SelectedCustomTheme { get; set; } = null;
        public bool DebugDisableVersionPackageCleanup { get; set; } = false;
        public WebEnvironment WebEnvironment { get; set; } = WebEnvironment.Production;

        public CleanerOptions CleanerOptions { get; set; } = CleanerOptions.TwoWeeks;
        public List<string> CleanerDirectories { get; set; } = new List<string> {
            "RobloxCache",
            "RobloxStudioCache",
            "RobloxLogs",
            "XClientLogs"
        };
        public bool EnableWindowManipulation { get; set; } = false;
        public bool FakeBorderlessFullscreen { get; set; } = false;
        public bool UseDiscordRichPresence { get; set; } = true;
        public DiscordRPCStatusDisplay RichPresenceStatusDisplayType { get; set; } = DiscordRPCStatusDisplay.Name;
        public CustomPresenceSettings CustomPresence { get; set; } = new();
        public bool HideRPCButtons { get; set; } = true;
        public bool AllowDiscordInvites { get; set; } = false;
        public bool ShowAccountOnRichPresence { get; set; } = false;
        public bool ShowServerDetails { get; set; } = false;
        public ObservableCollection<CustomIntegration> CustomIntegrations { get; set; } = new();
        public string MatchaLocation { get; set; } = "";
        public bool AutoRejoin { get; set; } = false;
        public bool TrackPlaytime { get; set; } = true;
        public bool CloseCrashHandler { get; set; } = false;
        public bool ShowGameInTitle { get; set; } = false;
        public bool ShowGameAsIcon { get; set; } = false;

        public RobloxGpu RobloxGpu { get; set; } = RobloxGpu.Automatic;
        public RobloxPriority RobloxPriority { get; set; } = RobloxPriority.Normal;
        public int RobloxCoreCount { get; set; } = 0;
        public bool RobloxOneThreadPerCore { get; set; } = false;

        public bool PerformanceMode
        {
            set
            {
                if (!value)
                    return;

                RobloxPriority = RobloxPriority.High;
                RobloxGpu = RobloxGpu.HighPerformance;
            }
        }

        public int RobloxWidth { get; set; } = 0;
        public int RobloxHeight { get; set; } = 0;
        public ResolutionMode ResolutionMode { get; set; } = ResolutionMode.Screen;
        public bool RestoreResolutionWhenUnfocused { get; set; } = false;

        public bool ShowOverlay { get; set; } = false;
        public OverlayPosition OverlayPosition { get; set; } = OverlayPosition.BottomLeft;
        public OverlaySize OverlaySize { get; set; } = OverlaySize.Normal;
        public int OverlayOpacity { get; set; } = 70;
        public bool OverlayShortcut { get; set; } = true;
        public bool OverlayShowFps { get; set; } = true;
        public bool OverlayShowLows { get; set; } = true;
        public bool OverlayShowFrameTime { get; set; } = true;
        public bool OverlayShowCpu { get; set; } = true;
        public bool OverlayShowGpu { get; set; } = true;
        public bool OverlayShowCores { get; set; } = true;
        public bool RecordPerformance { get; set; } = true;

        public bool UseDisableAppPatch { get; set; } = false;
    }
}
