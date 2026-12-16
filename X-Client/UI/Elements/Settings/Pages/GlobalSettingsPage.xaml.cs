using System.Windows;
using System.Windows.Input;

using XClient.UI.ViewModels.Settings;
using Wpf.Ui.Mvvm.Contracts;

namespace XClient.UI.Elements.Settings.Pages
{
    public partial class GlobalSettingsPage
    {
        private GlobalSettingsViewModel _viewModel = null!;

        public GlobalSettingsPage()
        {
            SetupViewModel();
            InitializeComponent();
        }

        private void SetupViewModel()
        {
            _viewModel = new GlobalSettingsViewModel();

            DataContext = _viewModel;
        }

        private void ValidateFloat(object sender, TextCompositionEventArgs e) => e.Handled = !Regex.IsMatch(e.Text, @"^\d*\.?\d*$");
    }
}
