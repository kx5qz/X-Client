using System.Windows;

using XClient.UI.ViewModels.Settings;

namespace XClient.UI.Elements.Settings.Pages
{
    public partial class DiscordPage
    {
        private readonly DiscordViewModel _viewModel = new();

        public DiscordPage()
        {
            DataContext = _viewModel;
            InitializeComponent();
        }

        private void Page_Loaded(object sender, RoutedEventArgs e) => _viewModel.ShowImages();
    }
}
