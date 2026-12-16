using XClient.UI.ViewModels.Settings;

namespace XClient.UI.Elements.Settings.Pages
{
    public partial class RobloxWindowPage
    {
        public RobloxWindowPage()
        {
            DataContext = new RobloxWindowViewModel();
            InitializeComponent();
        }
    }
}
