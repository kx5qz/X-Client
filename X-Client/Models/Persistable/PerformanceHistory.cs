namespace XClient.Models.Persistable
{
    public class PerformanceHistory
    {
        public List<PerformanceSession> Sessions { get; set; } = new();
    }

    public class PerformanceSession
    {
        public long UniverseId { get; set; }

        public string Name { get; set; } = "";

        public DateTime Date { get; set; }

        public long Seconds { get; set; }

        public int Width { get; set; }

        public int Height { get; set; }

        public string Preset { get; set; } = "";

        public double AverageFps { get; set; }

        public double OnePercentLow { get; set; }

        public double PointOnePercentLow { get; set; }
    }
}
