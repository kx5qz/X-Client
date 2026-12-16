using XClient.UI.ViewModels.Settings;

namespace XClient.UI.Elements.Settings.Pages
{
    public partial class ModsPage
    {
        public ModsPage()
        {
            DataContext = new ModsViewModel();
            InitializeComponent();
        }
    }
}
