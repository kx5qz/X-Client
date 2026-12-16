using XClient.UI.ViewModels.Settings;

namespace XClient.UI.Elements.Settings.Pages
{
    public partial class AccountsPage
    {
        public AccountsPage()
        {
            var viewModel = new AccountsViewModel();

            DataContext = viewModel;
            InitializeComponent();

            Loaded += async (_, _) => await viewModel.Load();
        }
    }
}
