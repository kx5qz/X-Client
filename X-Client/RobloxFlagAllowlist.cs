namespace XClient
{
    public static class RobloxFlagAllowlist
    {
        public static readonly IReadOnlyList<AllowedFlag> Flags = new AllowedFlag[]
        {
            new("DFIntDebugFRMQualityLevelOverride", AllowedFlagGroup.Quality) { Min = 1, Max = 21 },
            new("FIntDebugForceMSAASamples", AllowedFlagGroup.Quality) { Values = new[] { "1", "2", "4" } },
            new("DFFlagDisableDPIScale", AllowedFlagGroup.Quality),
            new("DFFlagTextureQualityOverrideEnabled", AllowedFlagGroup.Quality),
            new("DFIntTextureQualityOverride", AllowedFlagGroup.Quality) { Values = new[] { "0", "1", "2", "3" } },

            new("FFlagDebugSkyGray", AllowedFlagGroup.World),
            new("DFFlagDebugPauseVoxelizer", AllowedFlagGroup.World),
            new("FIntFRMMaxGrassDistance", AllowedFlagGroup.World),
            new("FIntFRMMinGrassDistance", AllowedFlagGroup.World),
            new("FIntGrassMovementReducedMotionFactor", AllowedFlagGroup.World),

            new("DFIntCSGLevelOfDetailSwitchingDistance", AllowedFlagGroup.Meshes),
            new("DFIntCSGLevelOfDetailSwitchingDistanceL12", AllowedFlagGroup.Meshes),
            new("DFIntCSGLevelOfDetailSwitchingDistanceL23", AllowedFlagGroup.Meshes),
            new("DFIntCSGLevelOfDetailSwitchingDistanceL34", AllowedFlagGroup.Meshes),

            new("FFlagDebugGraphicsPreferD3D11", AllowedFlagGroup.Renderer),
            new("FFlagDebugGraphicsPreferVulkan", AllowedFlagGroup.Renderer),
            new("FFlagDebugGraphicsPreferOpenGL", AllowedFlagGroup.Renderer),
            new("FFlagHandleAltEnterFullscreenManually", AllowedFlagGroup.Renderer) { IsLocked = true }
        };

        private static readonly HashSet<string> Names = Flags.Select(x => x.Name).ToHashSet();

        public static bool IsIgnored(string flag) => !Names.Contains(flag);
    }
}
