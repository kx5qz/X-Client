namespace XClient.Models.APIs.RoValra
{
    public class RoValraDatacenter
    {
        [JsonPropertyName("location")]
        public RoValraDatacenterLocation Location { get; set; } = new();

        [JsonPropertyName("inactive")]
        public bool Inactive { get; set; }
    }

    public class RoValraDatacenterLocation
    {
        [JsonPropertyName("city")]
        public string? City { get; set; }

        [JsonPropertyName("country")]
        public string? CountryCode { get; set; }

        [JsonPropertyName("country_name")]
        public string? Country { get; set; }
    }

    public class RoValraServerList
    {
        [JsonPropertyName("servers")]
        public List<RoValraServer>? Servers { get; set; }
    }

    public class RoValraServer
    {
        [JsonPropertyName("server_id")]
        public string ServerId { get; set; } = "";

        [JsonPropertyName("city")]
        public string? City { get; set; }

        [JsonPropertyName("country")]
        public string? Country { get; set; }

        [JsonPropertyName("first_seen")]
        public DateTime FirstSeen { get; set; }
    }
}
