using System.IO.MemoryMappedFiles;

namespace XClient.Integrations.Overlay
{
    public static class CpuTemperature
    {
        public const string CoreTempMap = "CoreTempMappingObjectEx";
        public const string HWiNFOMap = @"Global\HWiNFO_SENS_SM2";

        public static (double Temperature, string Source)? Read() => ReadCoreTemp(CoreTempMap) ?? ReadHWiNFO(HWiNFOMap);

        public static (double, string)? ReadCoreTemp(string map) => ReadMap(map, view =>
        {
            const int CoreCount = 1536;
            const int CpuCount = 1540;
            const int TjMax = 1024;
            const int Temperatures = 1544;
            const int IsFahrenheit = 2684;
            const int IsDistanceToTjMax = 2685;

            int cores = (int)Math.Min(view.ReadUInt32(CoreCount) * Math.Max(view.ReadUInt32(CpuCount), 1), 256);

            if (cores == 0)
                return null;

            bool isDistance = view.ReadByte(IsDistanceToTjMax) != 0;

            double hottest = Enumerable.Range(0, cores)
                .Select(i => (double)view.ReadSingle(Temperatures + i * 4))
                .Select(x => isDistance ? view.ReadUInt32(TjMax) - x : x)
                .Max();

            if (view.ReadByte(IsFahrenheit) != 0)
                hottest = (hottest - 32) * 5 / 9;

            return IsPlausible(hottest) ? (hottest, "Core Temp") : null;
        });

        public static (double, string)? ReadHWiNFO(string map) => ReadMap(map, view =>
        {
            const uint Signature = 0x53695748;
            const uint TypeTemperature = 1;

            if (view.ReadUInt32(0) != Signature)
                return null;

            long offset = view.ReadUInt32(32);
            long size = view.ReadUInt32(36);
            long count = view.ReadUInt32(40);

            (int Rank, double Value)? best = null;

            for (long i = 0; i < count; i++)
            {
                long entry = offset + i * size;

                if (view.ReadUInt32(entry) != TypeTemperature)
                    continue;

                var label = new byte[128];
                view.ReadArray(entry + 12, label, 0, label.Length);

                int rank = RankLabel(Encoding.ASCII.GetString(label).Split('\0')[0]);
                double value = view.ReadDouble(entry + 284);

                if (rank >= 0 && IsPlausible(value) && (best is null || rank < best.Value.Rank))
                    best = (rank, value);
            }

            return best is null ? null : (best.Value.Value, "HWiNFO");
        });

        private static int RankLabel(string label)
        {
            string[] names = { "CPU (Tctl/Tdie)", "CPU Die (average)", "CPU Package", "CPU (Tctl)", "Core Max" };
            return Array.FindIndex(names, x => label.StartsWith(x, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsPlausible(double temperature) => temperature is > 0 and < 150;

        private static (double, string)? ReadMap(string name, Func<MemoryMappedViewAccessor, (double, string)?> read)
        {
            try
            {
                using var file = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read);
                using var view = file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                return read(view);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return null;
            }
        }
    }
}
