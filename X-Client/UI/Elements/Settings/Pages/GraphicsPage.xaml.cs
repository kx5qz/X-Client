using System.Windows;

using XClient.UI.ViewModels.Settings;

namespace XClient.UI.Elements.Settings.Pages
{
    public partial class GraphicsPage
    {
        public GraphicsPage()
        {
            DataContext = new GraphicsViewModel();
            InitializeComponent();
        }

        private void Page_Loaded(object sender, RoutedEventArgs e) => DataContext = new GraphicsViewModel();
    }
}
