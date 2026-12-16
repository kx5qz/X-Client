namespace XClient.Models
{
    public enum AllowedFlagGroup
    {
        Quality,
        World,
        Meshes,
        Renderer
    }

    public record AllowedFlag(string Name, AllowedFlagGroup Group)
    {
        public bool IsSwitch => Name.Contains("FFlag");

        public IReadOnlyList<string>? Values { get; init; }

        public int Min { get; init; } = 0;

        public int Max { get; init; } = Int32.MaxValue;

        public bool IsLocked { get; init; }
    }
}
