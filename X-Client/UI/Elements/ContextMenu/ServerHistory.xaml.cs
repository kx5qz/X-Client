using XClient.Integrations;
using XClient.UI.ViewModels.ContextMenu;

namespace XClient.UI.Elements.ContextMenu
{
    public partial class ServerHistory
    {
        public ServerHistory(ActivityWatcher watcher)
        {
            var viewModel = new ServerHistoryViewModel(watcher);

            viewModel.RequestCloseEvent += (_, _) => Close();
            Closed += (_, _) => viewModel.Dispose();

            DataContext = viewModel;
            InitializeComponent();
        }
    }
}
