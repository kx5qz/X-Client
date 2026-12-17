namespace XClient.Integrations.Overlay
{
    public record OverlayRow(string Label, string Value);

    public record OverlayContent(IReadOnlyList<OverlayRow> Rows, IReadOnlyList<double>? Graph)
    {
        private const string NoValue = "-";

        public static bool NeedsFrames(Settings settings) => settings.OverlayShowFps || settings.OverlayShowLows || settings.OverlayShowFrameTime;

        public static bool NeedsHardware(Settings settings) => settings.OverlayShowCpu || settings.OverlayShowGpu || settings.OverlayShowCores;

        public static OverlayContent Build(Settings settings, HardwareStats? hardware, FrameReading? frames, bool canCountFrames)
        {
            var rows = new List<OverlayRow>();

            static string Join(double? usage, double? temperature) => string.Join("  ", new[]
            {
                usage is null ? null : $"{usage:0}%",
                temperature is null ? null : $"{temperature:0}°C"
            }.Where(x => x is not null));

            void Add(bool enabled, string label, string value)
            {
                if (enabled && value.Length > 0)
                    rows.Add(new(label, value));
            }

            Add(canCountFrames && settings.OverlayShowFps, "FPS", frames is null ? NoValue : $"{frames.Fps:0}");
            Add(canCountFrames && settings.OverlayShowLows, Strings.Overlay_OnePercentLow, frames is null ? NoValue : $"{frames.OnePercentLow:0}");

            if (hardware is not null)
            {
                Add(settings.OverlayShowCpu, "CPU", Join(hardware.CpuUsage, hardware.CpuTemperature));
                Add(settings.OverlayShowGpu, "GPU", Join(hardware.GpuUsage, hardware.GpuTemperature));
                Add(settings.OverlayShowCores, Strings.Overlay_Cores, hardware.CoresUsed is null ? "" : $"{hardware.CoresUsed:0.0} / {hardware.CoreCount}");
            }

            bool showFrameTime = canCountFrames && settings.OverlayShowFrameTime;

            Add(showFrameTime, Strings.Overlay_FrameTime, frames is null ? NoValue : $"{frames.FrameTime:0.0} ms");

            return new(rows, showFrameTime ? frames?.Graph ?? Array.Empty<double>() : null);
        }
    }
}
