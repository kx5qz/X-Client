using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Common;
using Wpf.Ui.Controls;

using XClient.UI.ViewModels.Settings;
using XClient.UI.Elements.Settings.Pages;
using XClient.UI.Elements.Controls;

namespace XClient.UI.Elements.Settings
{
    public partial class MainWindow : INavigationWindow
    {
        private Models.Persistable.WindowState _state => App.State.Prop.SettingsWindow;

        private Task<List<SearchBarItem>>? _searchIndex;

        public MainWindow(bool showAlreadyRunningWarning)
        {
            var viewModel = new MainWindowViewModel();

            viewModel.RequestSaveNoticeEvent += (_, _) => SettingsSavedSnackbar.Show();
            viewModel.RequestCloseWindowEvent += (_, _) => Close();

            DataContext = viewModel;

            InitializeComponent();

            App.Logger.WriteLine("MainWindow", "Initializing settings window");

            if (showAlreadyRunningWarning)
                ShowAlreadyRunningSnackbar();

            gbs.Opacity = viewModel.GBSEnabled ? 1 : 0.5;
            gbs.IsEnabled = viewModel.GBSEnabled;

            LoadState();
            ApplyBackground();

            string? lastPageName = App.State.Prop.LastPage;
            Type? lastPage = lastPageName is null ? null : Type.GetType(lastPageName);

            if (lastPage is not null && (lastPage != typeof(GlobalSettingsPage) || App.GlobalSettings.Loaded))
                RootNavigation.SelectedPageIndex = Math.Max(0, RootNavigation.Items.OfType<NavigationItem>().ToList().FindIndex(x => x.PageType == lastPage));

            App.RemoteData.Subscribe((object? sender, EventArgs e) => {
                RemoteDataBase Data = App.RemoteData.Prop;

                AlertBar.Visibility = Data.AlertEnabled ? Visibility.Visible : Visibility.Collapsed;
                AlertBar.Message = Data.AlertContent;
                AlertBar.Severity = Data.AlertSeverity;

                if (Data.KillFlags)
                    fastflags.PageType = typeof(FastFlagsDisabled);
            });

            RootNavigation.Navigated += OnNavigation!;

            void OnNavigation(object? sender, RoutedNavigationEventArgs e)
            {
                INavigationItem? currentPage = RootNavigation.Current;

                App.State.Prop.LastPage = currentPage?.PageType.FullName!;
            }
        }

        public async void ApplyBackground()
        {
            const string LOG_IDENT = "MainWindow::ApplyBackground";

            string path = App.Settings.Prop.BackgroundImage;

            BackgroundPicture.Opacity = Math.Clamp(App.Settings.Prop.BackgroundImageOpacity, 0, 100) / 100d;

            if (path == (string?)BackgroundPicture.Tag)
                return;

            BackgroundPicture.Tag = path;
            BackgroundPicture.Source = null;

            if (!File.Exists(path))
                return;

            try
            {
                int screenWidth = System.Windows.Forms.Screen.AllScreens.Max(x => x.Bounds.Width);
                var picture = await Task.Run(() => LoadPicture(path, screenWidth));

                if (path != (string?)BackgroundPicture.Tag)
                    return;

                BackgroundPicture.Source = picture;
                BackgroundPicture.BeginAnimation(OpacityProperty, new DoubleAnimation(0, BackgroundPicture.Opacity, TimeSpan.FromMilliseconds(250)) { FillBehavior = FillBehavior.Stop });
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Couldn't show the background picture");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static ImageSource LoadPicture(string path, int maxWidth)
        {
            using var stream = File.OpenRead(path);

            int width = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).PixelWidth;
            stream.Position = 0;

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;

            if (width > maxWidth)
                image.DecodePixelWidth = maxWidth;

            image.EndInit();
            image.Freeze();

            return image;
        }

        public void LoadState()
        {
            if (_state.Width > 0)
                this.Width = _state.Width;

            double[] oldDefaultHeights = { 670, 710 };

            if (_state.Height > 0 && !oldDefaultHeights.Contains(_state.Height))
                this.Height = _state.Height;

            this.Height = Math.Min(this.Height, SystemParameters.WorkArea.Height);

            if (IsOnScreen(_state.Left, _state.Top))
            {
                this.WindowStartupLocation = WindowStartupLocation.Manual;
                this.Left = _state.Left;
                this.Top = _state.Top;
            }
        }

        private bool IsOnScreen(double left, double top)
        {
            const double margin = 100;

            if (left == 0 && top == 0)
                return false;

            var screens = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

            return left + Width >= screens.Left + margin
                && left <= screens.Right - margin
                && top >= screens.Top
                && top <= screens.Bottom - margin;
        }

        private async void ShowAlreadyRunningSnackbar()
        {
            await Task.Delay(500);
            AlreadyRunningSnackbar.Show();
        }

        #region INavigationWindow methods

        public Frame GetFrame() => RootFrame;

        public INavigation GetNavigation() => RootNavigation;

        public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

        public void SetPageService(IPageService pageService) => RootNavigation.PageService = pageService;

        public void ShowWindow() => Show();

        public void CloseWindow() => Close();

        #endregion INavigationWindow methods

        private void WpfUiWindow_Closing(object sender, CancelEventArgs e)
        {
            if (App.Settings.HasUnsavedChanges || App.FastFlags.Changed || App.GlobalSettings.HasUnsavedChanges || App.PendingSettingTasks.Any())
            {
                var result = Frontend.ShowMessageBox(Strings.Menu_UnsavedChanges, MessageBoxImage.Warning, MessageBoxButton.YesNo);

                if (result != MessageBoxResult.Yes)
                    e.Cancel = true;
            }

            Rect bounds = WindowState == System.Windows.WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;

            _state.Width = bounds.Width;
            _state.Height = bounds.Height;

            _state.Top = bounds.Top;
            _state.Left = bounds.Left;

            App.State.Save();
        }

        private void WpfUiWindow_Closed(object sender, EventArgs e)
        {
            if (App.LaunchSettings.TestModeFlag.Active)
                LaunchHandler.LaunchRoblox(LaunchMode.Player);
            else
                App.SoftTerminate();
        }

        private Task<List<SearchBarItem>> GetSearchIndex() => _searchIndex ??= BuildSearchIndex();

        private async Task<List<SearchBarItem>> BuildSearchIndex()
        {
            const string LOG_IDENT = "MainWindow::BuildSearchIndex";

            var index = new List<SearchBarItem>();

            foreach (var item in RootNavigation.Items.OfType<NavigationItem>().ToList())
            {
                if (item.PageType is null || item.Visibility != Visibility.Visible)
                    continue;

                if (item.Content is string pageName)
                    index.Add(new SearchBarItem { DisplayName = pageName, PageType = item.PageType });

                await Dispatcher.Yield(DispatcherPriority.Background);

                try
                {
                    if (Activator.CreateInstance(item.PageType) is not Page page)
                        continue;

                    foreach (var option in FindLogicalChildren<OptionControl>(page))
                    {
                        if (!string.IsNullOrWhiteSpace(option.Header))
                            index.Add(new SearchBarItem { DisplayName = option.Header, PageType = item.PageType });
                    }
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Could not index {item.PageType.Name}");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }

            return index;
        }

        private static IEnumerable<T> FindLogicalChildren<T>(DependencyObject depObj) where T : DependencyObject
        {
            if (depObj == null)
                yield break;

            foreach (object rawChild in LogicalTreeHelper.GetChildren(depObj))
            {
                if (rawChild is DependencyObject child)
                {
                    if (child is T t)
                    {
                        yield return t;
                    }

                    foreach (T childOfChild in FindLogicalChildren<T>(child))
                    {
                        yield return childOfChild;
                    }
                }
            }
        }

        private List<SearchBarItem> Search(string? query)
        {
            query = query?.Trim();

            if (_searchIndex is not { IsCompletedSuccessfully: true } || string.IsNullOrEmpty(query))
                return new();

            return _searchIndex.Result
                .Where(x => x.DisplayName.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                .OrderByDescending(x => x.DisplayName.Equals(query, StringComparison.CurrentCultureIgnoreCase))
                .ThenByDescending(x => x.DisplayName.StartsWith(query, StringComparison.CurrentCultureIgnoreCase))
                .ToList();
        }

        private async void SearchBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (_searchIndex is not null)
                return;

            await GetSearchIndex();

            ShowSuggestions();
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ShowSuggestions();

        private void ShowSuggestions()
        {
            var suggestions = Search(SearchBox.Text).Select(x => x.DisplayName).Distinct().ToList();

            SearchBox.ItemsSource = suggestions;
            SearchBox.IsSuggestionListOpen = suggestions.Count > 0;
        }

        private void SearchBox_SuggestionChosen(object sender, RoutedEventArgs e) => OpenFirstSearchResult();

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
                return;

            SearchBox.IsSuggestionListOpen = false;
            OpenFirstSearchResult();
            e.Handled = true;
        }

        private async void OpenFirstSearchResult()
        {
            await GetSearchIndex();

            var result = Search(SearchBox.Text).FirstOrDefault();

            if (result is null)
                return;

            Navigate(result.PageType);

            for (int i = 0; i < 20 && RootFrame.Content?.GetType() != result.PageType; i++)
                await Task.Delay(50);

            if (RootFrame.Content is not Page page || page.GetType() != result.PageType)
                return;

            var option = FindLogicalChildren<OptionControl>(page).FirstOrDefault(x => x.Header == result.DisplayName);

            if (option is null)
                return;

            for (DependencyObject? parent = option; parent is not null; parent = LogicalTreeHelper.GetParent(parent))
            {
                if (parent is TabItem tab)
                    tab.IsSelected = true;
            }

            await Dispatcher.Yield(DispatcherPriority.Loaded);
            option.BringIntoView();

            option.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(220))
            {
                AutoReverse = true,
                RepeatBehavior = new RepeatBehavior(2),
                FillBehavior = FillBehavior.Stop
            });
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);

            if (e.Handled || Keyboard.Modifiers != ModifierKeys.Control)
                return;

            if (e.Key == Key.F)
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == Key.S)
            {
                (Keyboard.FocusedElement as System.Windows.Controls.TextBox)?
                    .GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();

                ((MainWindowViewModel)DataContext).SaveSettingsCommand.Execute(null);
                e.Handled = true;
            }
        }
    }
}
