using XClient.Models.SettingTasks.Base;

namespace XClient.Models.SettingTasks
{
    public class FileModPresetTask : StringBaseTask
    {
        private readonly string[] _paths;

        public FileModPresetTask(string name, params string[] paths) : base("ModPreset", name)
        {
            _paths = paths.Select(x => Path.Combine(Paths.Modifications, x)).ToArray();

            if (File.Exists(_paths[0]))
                OriginalState = _paths[0];
        }

        public override void Execute()
        {
            if (String.IsNullOrEmpty(NewState))
            {
                foreach (string path in _paths.Where(File.Exists))
                {
                    Filesystem.AssertReadOnly(path);
                    File.Delete(path);
                }
            }
            else if (File.Exists(NewState) && !_paths.Contains(NewState, StringComparer.OrdinalIgnoreCase))
            {
                foreach (string path in _paths)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    Filesystem.AssertReadOnly(path);
                    File.Copy(NewState, path, true);
                }

                OriginalState = _paths[0];
                return;
            }

            OriginalState = NewState;
        }
    }
}
