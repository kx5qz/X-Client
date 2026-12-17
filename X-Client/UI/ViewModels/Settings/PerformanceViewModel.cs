using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using Wpf.Ui.Common.Interfaces;

using XClient.Integrations;

using XClient.Integrations.Overlay;

namespace XClient.UI.ViewModels.Settings
{
    public record ResolutionOption(int Width, int Height, string Name);

    public record GraphicsCardOption(RobloxGpu Gpu, string Name);

    public record CoreOption(int Count, string Name);

    public record PerformanceHistoryItem(string Name, string Details, string Average, string OnePercentLow, string PointOnePercentLow, int? Change)
    {
        public string ChangeText => Change is null ? "" : $"{Change:+0;-0;0}%";

        public bool IsBetter => Change > 0;

        public bool IsWorse => Change < 0;
    }

    public class PerformanceViewModel : NotifyPropertyChangedViewModel, INavigationAware
    {
        private const int MinWidth = 800;
        private const int MinHeight = 600;

        private readonly string _graphicsCard = Displays.GetPrimaryAdapterName();

        public GlobalSettingsViewModel InGame { get; } = new();

        public IReadOnlyList<ResolutionOption> Resolutions { get; }

        public PerformanceViewModel()
        {
            Resolutions = BuildResolutions(
                Displays.GetModes(Displays.PrimaryDevice),
                Displays.GetCurrentMode(Displays.PrimaryDevice),
                App.Settings.Prop.RobloxWidth,
                App.Settings.Prop.RobloxHeight);
        }

        public static IReadOnlyList<ResolutionOption> BuildResolutions(IReadOnlyCollection<DisplayMode> modes, DisplayMode? current, int selectedWidth, int selectedHeight)
        {
            var sizes = modes
                .Where(x => x.Width >= MinWidth && x.Height >= MinHeight)
                .Where(x => current is null || (x.Width <= current.Width && x.Height <= current.Height && (x.Width, x.Height) != (current.Width, current.Height)))
                .Select(x => (x.Width, x.Height))
                .ToHashSet();

            if (selectedWidth > 0 && selectedHeight > 0)
                sizes.Add((selectedWidth, selectedHeight));

            var options = new List<ResolutionOption> { new(0, 0, Strings.Menu_Performance_Resolution_Off) };

            foreach (var (width, height) in sizes.OrderByDescending(x => x.Width * x.Height).ThenByDescending(x => x.Width))
            {
                string name = $"{width} × {height}";
                int refreshRate = Displays.FindMode(modes, width, height, current?.RefreshRate ?? 0)?.RefreshRate ?? 0;

                if (current is not null && refreshRate > 0 && refreshRate < current.RefreshRate)
                    name += $" ({refreshRate} Hz)";

                options.Add(new(width, height, name));
            }

            return options;
        }

        public ResolutionOption? SelectedResolution
        {
            get => Resolutions.FirstOrDefault(x => x.Width == App.Settings.Prop.RobloxWidth && x.Height == App.Settings.Prop.RobloxHeight);
            set
            {
                if (value is null)
                    return;

                App.Settings.Prop.RobloxWidth = value.Width;
                App.Settings.Prop.RobloxHeight = value.Height;

                OnPropertyChanged(nameof(SelectedResolution));
                OnPropertyChanged(nameof(ResolutionEnabled));
                OnPropertyChanged(nameof(RestoreWhenUnfocusedAllowed));
            }
        }

        public bool ResolutionEnabled => App.Settings.Prop.RobloxWidth > 0;

        public ResolutionMode[] ResolutionModes { get; } = Enum.GetValues<ResolutionMode>();

        public ResolutionMode ResolutionMode
        {
            get => App.Settings.Prop.ResolutionMode;
            set
            {
                App.Settings.Prop.ResolutionMode = value;

                OnPropertyChanged(nameof(ResolutionModeDescription));
                OnPropertyChanged(nameof(RestoreWhenUnfocusedAllowed));
            }
        }

        public string ResolutionModeDescription => ResolutionMode == ResolutionMode.Screen
            ? Strings.Menu_Performance_ResolutionMode_Screen
            : Strings.Menu_Performance_ResolutionMode_Window;

        public bool RestoreWhenUnfocusedAllowed => ResolutionEnabled && ResolutionMode == ResolutionMode.Screen;

        public bool RestoreWhenUnfocused
        {
            get => App.Settings.Prop.RestoreResolutionWhenUnfocused;
            set => App.Settings.Prop.RestoreResolutionWhenUnfocused = value;
        }

        private bool IsAmd => HasName("AMD") || HasName("Radeon");

        private bool IsNvidia => HasName("NVIDIA");

        private bool HasName(string name) => _graphicsCard.Contains(name, StringComparison.OrdinalIgnoreCase);

        public string UpscalingDescription =>
            IsAmd ? Strings.Menu_Performance_Upscaling_Amd
            : IsNvidia ? Strings.Menu_Performance_Upscaling_Nvidia
            : Strings.Menu_Performance_Upscaling_Other;

        public string UpscalingLink => IsNvidia
            ? "https://nvidia.custhelp.com/app/answers/detail/a_id/5280/~/how-to-enable-nvidia-image-scaling"
            : "https://www.amd.com/en/resources/support-articles/faqs/DH3-040.html";

        #region Overlay

        public bool OverlayEnabled
        {
            get => App.Settings.Prop.ShowOverlay;
            set
            {
                App.Settings.Prop.ShowOverlay = value;
                OnPropertyChanged(nameof(OverlayEnabled));
                OnPropertyChanged(nameof(OverlayNeedsFpsAccess));
                OnPropertyChanged(nameof(HistoryNeedsFpsAccess));
            }
        }

        private static readonly HardwareStats PreviewHardware = new(
            CpuUsage: 34,
            CpuTemperature: CpuTemperature.Read() is null ? null : 61,
            CoresUsed: 2.4,
            CoreCount: Math.Max(CpuTopology.Cores.Count, 1),
            GpuUsage: 78,
            GpuTemperature: 64);

        private static readonly FrameReading PreviewFrames = new(
            Fps: 144,
            FrameTime: 6.9,
            OnePercentLow: 96,
            Graph: Enumerable.Range(0, FrameTimes.GraphPoints)
                .Select(i => 7 + 0.5 * Math.Sin(i * 1.7) + 0.4 * Math.Sin(i * 0.31) + (i == 41 ? 6 : i == 88 ? 10 : 0))
                .ToList());

        public OverlayContent OverlayPreview => OverlayContent.Build(App.Settings.Prop, PreviewHardware, PreviewFrames, true);

        public HorizontalAlignment OverlayPreviewSide => OverlayPosition is OverlayPosition.TopRight or OverlayPosition.BottomRight
            ? HorizontalAlignment.Right
            : HorizontalAlignment.Left;

        public VerticalAlignment OverlayPreviewHeight => OverlayPosition is OverlayPosition.BottomLeft or OverlayPosition.BottomRight
            ? VerticalAlignment.Bottom
            : VerticalAlignment.Top;

        public OverlayPosition[] OverlayPositions { get; } = Enum.GetValues<OverlayPosition>();

        public OverlayPosition OverlayPosition
        {
            get => App.Settings.Prop.OverlayPosition;
            set
            {
                App.Settings.Prop.OverlayPosition = value;

                OnPropertyChanged(nameof(OverlayPreviewSide));
                OnPropertyChanged(nameof(OverlayPreviewHeight));
            }
        }

        public OverlaySize[] OverlaySizes { get; } = Enum.GetValues<OverlaySize>();

        public OverlaySize OverlaySize
        {
            get => App.Settings.Prop.OverlaySize;
            set
            {
                App.Settings.Prop.OverlaySize = value;
                OnPropertyChanged(nameof(OverlaySize));
            }
        }

        public int OverlayOpacity
        {
            get => App.Settings.Prop.OverlayOpacity;
            set
            {
                App.Settings.Prop.OverlayOpacity = value;
                OnPropertyChanged(nameof(OverlayOpacity));
            }
        }

        public bool OverlayShortcut
        {
            get => App.Settings.Prop.OverlayShortcut;
            set => App.Settings.Prop.OverlayShortcut = value;
        }

        public bool OverlayFps
        {
            get => App.Settings.Prop.OverlayShowFps;
            set
            {
                App.Settings.Prop.OverlayShowFps = value;
                OnOverlayItemsChanged();
            }
        }

        public bool OverlayLows
        {
            get => App.Settings.Prop.OverlayShowLows;
            set
            {
                App.Settings.Prop.OverlayShowLows = value;
                OnOverlayItemsChanged();
            }
        }

        public bool OverlayFrameTime
        {
            get => App.Settings.Prop.OverlayShowFrameTime;
            set
            {
                App.Settings.Prop.OverlayShowFrameTime = value;
                OnOverlayItemsChanged();
            }
        }

        public bool OverlayCpu
        {
            get => App.Settings.Prop.OverlayShowCpu;
            set
            {
                App.Settings.Prop.OverlayShowCpu = value;
                OnOverlayItemsChanged();
            }
        }

        public bool OverlayGpu
        {
            get => App.Settings.Prop.OverlayShowGpu;
            set
            {
                App.Settings.Prop.OverlayShowGpu = value;
                OnOverlayItemsChanged();
            }
        }

        public bool OverlayCores
        {
            get => App.Settings.Prop.OverlayShowCores;
            set
            {
                App.Settings.Prop.OverlayShowCores = value;
                OnOverlayItemsChanged();
            }
        }

        private void OnOverlayItemsChanged()
        {
            OnPropertyChanged(nameof(OverlayPreview));
            OnPropertyChanged(nameof(OverlayNeedsFpsAccess));
            OnPropertyChanged(nameof(HistoryNeedsFpsAccess));
        }

        private static readonly bool _hasFpsAccess = FrameCounter.HasAccess();

        private static bool _fpsAccessPending = false;

        public bool OverlayNeedsFpsAccess => !_hasFpsAccess && OverlayEnabled && OverlayContent.NeedsFrames(App.Settings.Prop);

        public bool HistoryNeedsFpsAccess => !_hasFpsAccess && RecordPerformance && !OverlayNeedsFpsAccess;

        public bool CanRequestFpsAccess => !_fpsAccessPending;

        public string FpsAccessDescription => _fpsAccessPending
            ? Strings.Menu_Performance_FpsAccess_Pending
            : Strings.Menu_Performance_FpsAccess_Description;

        public ICommand RequestFpsAccessCommand => new AsyncRelayCommand(RequestFpsAccess);

        private async Task RequestFpsAccess()
        {
            if (!await FrameCounter.RequestAccess())
                return;

            _fpsAccessPending = true;
            OnPropertyChanged(nameof(CanRequestFpsAccess));
            OnPropertyChanged(nameof(FpsAccessDescription));
        }

        public string CpuTemperatureDescription => CpuTemperature.Read() is { } reading
            ? string.Format(Strings.Menu_Performance_CpuTemperature_Found, reading.Source, Math.Round(reading.Temperature))
            : Strings.Menu_Performance_CpuTemperature_Missing;

        #endregion

        #region History

        private const int HistoryLength = 10;

        private const int SmallestChange = 2;

        public bool RecordPerformance
        {
            get => App.Settings.Prop.RecordPerformance;
            set
            {
                App.Settings.Prop.RecordPerformance = value;

                OnPropertyChanged(nameof(HistoryNeedsFpsAccess));
                OnPropertyChanged(nameof(HistoryIsEmpty));
            }
        }

        public IReadOnlyList<PerformanceHistoryItem> History { get; private set; } = BuildHistory(PerformanceRecorder.GetSessions());

        public bool HasHistory => History.Count > 0;

        public bool HistoryIsEmpty => RecordPerformance && !HasHistory;

        public ICommand ClearHistoryCommand => new RelayCommand(ClearHistory);

        public static IReadOnlyList<PerformanceHistoryItem> BuildHistory(IReadOnlyList<PerformanceSession> sessions)
        {
            var items = new List<PerformanceHistoryItem>();

            for (int i = 0; i < sessions.Count && i < HistoryLength; i++)
            {
                var session = sessions[i];
                var before = sessions.Skip(i + 1).FirstOrDefault(x => x.UniverseId == session.UniverseId && x.AverageFps > 0);

                int? change = before is null ? null : (int)Math.Round((session.AverageFps / before.AverageFps - 1) * 100);

                if (change is > -SmallestChange and < SmallestChange)
                    change = 0;

                string details = $"{session.Date:g} • {PlaytimeTracker.Format(TimeSpan.FromSeconds(Math.Max(60, session.Seconds)))} • {session.Width} × {session.Height}";

                if (GraphicsPreset.GetName(session.Preset) is { } preset)
                    details += $" • {preset}";

                items.Add(new(
                    session.Name.Length > 0 ? session.Name : Strings.Menu_Performance_History_UnknownGame,
                    details,
                    string.Format(Strings.Menu_Performance_History_Fps, $"{session.AverageFps:0}"),
                    string.Format(Strings.Menu_Performance_History_OnePercentLow, $"{session.OnePercentLow:0}"),
                    string.Format(Strings.Menu_Performance_History_PointOnePercentLow, $"{session.PointOnePercentLow:0}"),
                    change));
            }

            return items;
        }

        private void LoadHistory()
        {
            History = BuildHistory(PerformanceRecorder.GetSessions());

            OnPropertyChanged(nameof(History));
            OnPropertyChanged(nameof(HasHistory));
            OnPropertyChanged(nameof(HistoryIsEmpty));
        }

        private void ClearHistory()
        {
            if (Frontend.ShowMessageBox(Strings.Menu_Performance_History_ClearConfirm, MessageBoxImage.Warning, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            PerformanceRecorder.Clear();
            LoadHistory();
        }

        #endregion

        #region CPU and graphics card

        public IReadOnlyList<GraphicsCardOption> GraphicsCardOptions { get; } = BuildGraphicsCardOptions(
            GraphicsCards.GetName(RobloxGpu.HighPerformance),
            GraphicsCards.GetName(RobloxGpu.PowerSaving));

        public bool HasMultipleGraphicsCards => GraphicsCardOptions.Count > 2;

        public static IReadOnlyList<GraphicsCardOption> BuildGraphicsCardOptions(string? fast, string? efficient)
        {
            var options = new List<GraphicsCardOption> { new(RobloxGpu.Automatic, Strings.Menu_Performance_Gpu_Automatic) };

            if (fast is not null)
                options.Add(new(RobloxGpu.HighPerformance, fast));

            if (efficient is not null && efficient != fast)
                options.Add(new(RobloxGpu.PowerSaving, efficient));

            return options;
        }

        public GraphicsCardOption? SelectedGraphicsCard
        {
            get => GraphicsCardOptions.FirstOrDefault(x => x.Gpu == App.Settings.Prop.RobloxGpu) ?? GraphicsCardOptions[0];
            set
            {
                if (value is not null)
                    App.Settings.Prop.RobloxGpu = value.Gpu;
            }
        }

        public RobloxPriority[] Priorities { get; } = Enum.GetValues<RobloxPriority>();

        public RobloxPriority Priority
        {
            get => App.Settings.Prop.RobloxPriority;
            set => App.Settings.Prop.RobloxPriority = value;
        }

        public IReadOnlyList<CoreOption> CoreOptions { get; } = BuildCoreOptions(CpuTopology.Cores.Count);

        public static IReadOnlyList<CoreOption> BuildCoreOptions(int coreCount)
        {
            var options = new List<CoreOption> { new(0, Strings.Menu_Performance_Cores_All) };

            for (int i = coreCount - 1; i >= 2; i--)
                options.Add(new(i, string.Format(Strings.Menu_Performance_Cores_Count, i, coreCount)));

            return options;
        }

        public CoreOption? SelectedCores
        {
            get => CoreOptions.FirstOrDefault(x => x.Count == App.Settings.Prop.RobloxCoreCount) ?? CoreOptions[0];
            set
            {
                if (value is not null)
                    App.Settings.Prop.RobloxCoreCount = value.Count;
            }
        }

        public bool HasMultipleThreadsPerCore => CpuTopology.HasMultipleThreadsPerCore;

        public bool OneThreadPerCore
        {
            get => App.Settings.Prop.RobloxOneThreadPerCore;
            set => App.Settings.Prop.RobloxOneThreadPerCore = value;
        }

        #endregion

        public void OnNavigatedTo()
        {
            OnPropertyChanged(nameof(CpuTemperatureDescription));
            LoadHistory();
        }

        public void OnNavigatedFrom() { }
    }
}
