using XClient.AppData;

namespace XClient.Distribution
{
    public class VNGGamesDist : CommonDist, IDistribution
    {
        public override string RobloxDomain { get; } = "robloxapp.vnggames.com";

        public override IAppData RobloxPlayerData { get; } = new RobloxPlayerVNGData();
        public override IAppData RobloxStudioData { get; } = new RobloxStudioData();
    }
}