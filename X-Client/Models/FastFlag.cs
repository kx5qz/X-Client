using System.ComponentModel;

namespace XClient.Models
{
    public class FastFlag : INotifyPropertyChanged
    {
        private string _name = null!;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                PropertyChanged?.Invoke(this, new(null));
            }
        }

        public string Value { get; set; } = null!;

        public bool Ignored => RobloxFlagAllowlist.IsIgnored(Name);

        public string Status => Ignored ? Strings.Menu_FastFlagEditor_Status_Ignored : Strings.Menu_FastFlagEditor_Status_Works;
    }
}
