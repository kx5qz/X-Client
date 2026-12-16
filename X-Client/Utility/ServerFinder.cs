using XClient.Models.APIs.RoValra;

namespace XClient.Utility
{
    public record ServerRegion(string City, string CountryCode, string Name);

    public static class ServerFinder
    {
        private const string ApiUrl = "https://apis.rovalra.com/v1";

        public static async Task<List<ServerRegion>> GetRegions()
        {
            var datacenters = await Http.GetJson<List<RoValraDatacenter>>(new Uri($"{ApiUrl}/datacenters/list"));

            return datacenters
                .Where(x => !x.Inactive && !String.IsNullOrWhiteSpace(x.Location.City) && !String.IsNullOrWhiteSpace(x.Location.CountryCode))
                .Select(x => x.Location)
                .Select(x => new ServerRegion(x.City!.Trim(), x.CountryCode!.Trim(), GetName(x.City, x.Country)))
                .DistinctBy(x => x.Name)
                .OrderBy(x => x.CountryCode).ThenBy(x => x.Name)
                .ToList();
        }

        public static async Task<List<RoValraServer>> GetServers(long placeId, ServerRegion? region)
        {
            string url = region is null
                ? $"{ApiUrl}/servers/newest?place_id={placeId}"
                : $"{ApiUrl}/servers/region?place_id={placeId}&country={Uri.EscapeDataString(region.CountryCode)}&city={Uri.EscapeDataString(region.City)}";

            var list = await Http.GetJson<RoValraServerList>(new Uri(url));

            return (list.Servers ?? new())
                .Where(x => Guid.TryParse(x.ServerId, out _))
                .DistinctBy(x => x.ServerId)
                .OrderByDescending(x => x.FirstSeen)
                .ToList();
        }

        public static string GetName(string? city, string? country) =>
            String.Join(", ", new[] { city?.Trim(), country?.Trim() }.Where(x => !String.IsNullOrEmpty(x)).Distinct());

        public static string GetJoinLink(long placeId, string serverId) => $"roblox://experiences/start?placeId={placeId}&gameInstanceId={serverId}";
    }
}
