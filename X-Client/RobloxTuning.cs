using Microsoft.Win32;

namespace XClient
{
    public static class RobloxTuning
    {
        private const string LOG_IDENT_CLASS = "RobloxTuning";

        private const string GpuPreferenceKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

        public static void SetGpuPreference(string executablePath)
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::SetGpuPreference";

            RobloxGpu gpu = App.Settings.Prop.RobloxGpu;

            if (string.IsNullOrEmpty(executablePath) || (gpu == RobloxGpu.Automatic && !App.State.Prop.GpuPreferenceSet))
                return;

            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(GpuPreferenceKey);

                string? existing = key.GetValue(executablePath) as string;
                string? updated = MergeGpuPreference(existing, gpu);

                if (updated is null)
                    key.DeleteValue(executablePath, false);
                else if (updated != existing)
                    key.SetValue(executablePath, updated);

                App.State.Prop.GpuPreferenceSet = gpu != RobloxGpu.Automatic;
                App.State.Save();

                App.Logger.WriteLine(LOG_IDENT, $"Set to {gpu} for {executablePath}");
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        public static string? MergeGpuPreference(string? existing, RobloxGpu gpu)
        {
            var parts = (existing ?? "")
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Where(x => !x.StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase) && !x.StartsWith("SpecificAdapter=", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (gpu != RobloxGpu.Automatic)
                parts.Add($"GpuPreference={(int)gpu}");

            return parts.Count == 0 ? null : string.Join(";", parts) + ";";
        }

        public static void ApplyCpuOptions(Process process)
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::ApplyCpuOptions";

            var settings = App.Settings.Prop;

            TryApply("priority", settings.RobloxPriority != RobloxPriority.Normal, () =>
                process.PriorityClass = settings.RobloxPriority == RobloxPriority.High ? ProcessPriorityClass.High : ProcessPriorityClass.AboveNormal);

            ulong? affinity = CpuTopology.GetAffinity(CpuTopology.Cores, settings.RobloxCoreCount, settings.RobloxOneThreadPerCore);

            TryApply("cores", affinity is not null, () => process.ProcessorAffinity = (IntPtr)(long)affinity!.Value);

            void TryApply(string name, bool wanted, Action apply)
            {
                if (!wanted)
                    return;

                try
                {
                    if (process.HasExited)
                        return;

                    apply();
                    App.Logger.WriteLine(LOG_IDENT, $"Set {name} of Roblox (PID {process.Id})");
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Couldn't set {name}: {ex.Message}");
                }
            }
        }
    }
}
