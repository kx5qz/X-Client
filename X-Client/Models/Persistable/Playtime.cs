namespace XClient.Models.Persistable
{
    public class Playtime
    {
        public Dictionary<long, GamePlaytime> Games { get; set; } = new();
    }

    public class GamePlaytime
    {
        public string Name { get; set; } = "";

        public long Seconds { get; set; }

        public DateTime LastPlayed { get; set; }
    }
}
