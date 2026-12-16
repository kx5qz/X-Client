using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace XClient.UI.ViewModels.Settings
{
    public class CustomFileOption : NotifyPropertyChangedViewModel
    {
        public record FileType(string Extension, byte[] Header);

        public static readonly FileType Png = new("png", new byte[] { 0x89, 0x50, 0x4E, 0x47 });

        public static readonly FileType Ogg = new("ogg", new byte[] { 0x4F, 0x67, 0x67, 0x53 });

        private readonly FileType _type;

        private readonly Action? _chosen;

        public FileModPresetTask Task { get; }

        public CustomFileOption(FileModPresetTask task, FileType type, Action? chosen = null)
        {
            Task = task;
            _type = type;
            _chosen = chosen;
        }

        private bool IsChosen => Task.NewState.Length > 0;

        public Visibility ChooseVisibility => IsChosen ? Visibility.Collapsed : Visibility.Visible;

        public Visibility RemoveVisibility => IsChosen ? Visibility.Visible : Visibility.Collapsed;

        public ICommand ChooseCommand => new RelayCommand(() =>
        {
            var dialog = new OpenFileDialog { Filter = $"{_type.Extension.ToUpperInvariant()}|*.{_type.Extension}" };

            if (dialog.ShowDialog() == true && !Choose(dialog.FileName))
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Mods_Custom_Invalid, _type.Extension.ToUpperInvariant()), MessageBoxImage.Error);
        });

        public ICommand RemoveCommand => new RelayCommand(() => SetState(""));

        public bool Choose(string path)
        {
            var header = new byte[_type.Header.Length];

            try
            {
                using var stream = File.OpenRead(path);

                if (stream.Read(header, 0, header.Length) != header.Length || !header.SequenceEqual(_type.Header))
                    return false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException("CustomFileOption::Choose", ex);
                return false;
            }

            _chosen?.Invoke();
            SetState(path);

            return true;
        }

        public void Forget()
        {
            Task.OriginalState = "";
            SetState("");
        }

        private void SetState(string path)
        {
            Task.NewState = path;

            OnPropertyChanged(nameof(ChooseVisibility));
            OnPropertyChanged(nameof(RemoveVisibility));
        }
    }
}
