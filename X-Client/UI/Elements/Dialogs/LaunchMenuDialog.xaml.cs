using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using XClient.UI.ViewModels.Dialogs;
using XClient.UI.ViewModels.Installer;
using Wpf.Ui.Mvvm.Interfaces;

namespace XClient.UI.Elements.Dialogs
{
    public partial class LaunchMenuDialog
    {
        public NextAction CloseAction = NextAction.Terminate;

        public LaunchMenuDialog()
        {
            var viewModel = new LaunchMenuViewModel();
            viewModel.CloseWindowRequest += (_, closeAction) =>
            {
                CloseAction = closeAction;
                Close();
            };

            DataContext = viewModel;

            InitializeComponent();

            if (JokeTitles.Length > 0 && Random.Shared.Next(100) == 0)
                LaunchTitle.Text = JokeTitles[Random.Shared.Next(JokeTitles.Length)];
        }

        private static readonly string[] JokeTitles =
        {
        };
    }
}
