using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace XClient.AppData
{
    public abstract class CommonAppData
    {
        public virtual string ExecutableName { get; } = null!;

        public virtual string BinaryType { get; } = null!;

        public virtual string AppDataDirectory { get; } = Path.Combine(Paths.LocalAppData, "Roblox");

        public string Directory => Path.Combine(Paths.Versions, State.VersionGuid);

        public string ExecutablePath => Path.Combine(Directory, ExecutableName);

        public virtual string CdnExtension { get; } = string.Empty;

        public virtual bool SupportsCustomDeployments { get; } = true;

        public virtual AppState State { get; } = null!;
    }
}
