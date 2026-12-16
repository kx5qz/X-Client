using XClient.UI.ViewModels.Settings;

namespace XClient.UI.Elements.Settings.Pages
{
    public partial class ServersPage
    {
        public ServersPage()
        {
            var viewModel = new ServersViewModel();

            DataContext = viewModel;
            InitializeComponent();

            Loaded += async (_, _) => await viewModel.LoadRegions();
        }
    }
}
