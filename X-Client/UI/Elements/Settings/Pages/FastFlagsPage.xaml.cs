using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Navigation;
using System.Collections.ObjectModel;

using XClient.UI.Elements.Dialogs;
using XClient.UI.ViewModels.Settings;

namespace XClient.UI.Elements.Settings.Pages
{
    public partial class FastFlagsPage
    {
        private readonly ObservableCollection<FastFlag> _fastFlagList = new();

        private readonly AllowedFlagsViewModel _allowedFlags = new();
        private readonly FastFlagsViewModel _options = new();

        private string _searchFilter = "";

        public FastFlagsPage()
        {
            InitializeComponent();

            DataContext = _allowedFlags;
            OptionsTab.DataContext = FlagsOffBar.DataContext = _options;
            _options.FlagsReplaced += (_, _) => ReloadAll();

            AllowedTab.Header = String.Format(Strings.Menu_FastFlagEditor_Allowed, RobloxFlagAllowlist.Flags.Count);

            _fastFlagList.CollectionChanged += (_, _) => UpdateCounts();
        }

        private void ReloadList()
        {
            DataGrid.CommitEdit(DataGridEditingUnit.Row, true);

            var selectedEntry = DataGrid.SelectedItem as FastFlag;

            _fastFlagList.Clear();

            foreach (var pair in App.FastFlags.Prop.OrderBy(x => x.Key))
            {
                if (!pair.Key.ToLower().Contains(_searchFilter.ToLower()))
                    continue;

                var entry = new FastFlag
                {
                    Name = pair.Key,
                    Value = pair.Value?.ToString() ?? ""
                };

                /* if (entry.Name.StartsWith("Disable"))
                {
                    entry.Enabled = false;
                    entry.Name = entry.Name[7..];
                } */

                _fastFlagList.Add(entry);
            }

            if (DataGrid.ItemsSource is null)
                DataGrid.ItemsSource = _fastFlagList;

            if (selectedEntry is null)
                return;

            var newSelectedEntry = _fastFlagList.Where(x => x.Name == selectedEntry.Name).FirstOrDefault();

            if (newSelectedEntry is null)
                return;
            
            DataGrid.SelectedItem = newSelectedEntry;
            DataGrid.ScrollIntoView(newSelectedEntry);
        }

        private static List<string> GetIgnoredFlags() => App.FastFlags.Prop.Keys.Where(RobloxFlagAllowlist.IsIgnored).ToList();

        private void UpdateCounts()
        {
            AllTab.Header = String.Format(Strings.Menu_FastFlagEditor_All, App.FastFlags.Prop.Count);
            NoFlagsText.Visibility = _fastFlagList.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            int count = GetIgnoredFlags().Count;

            RemoveIgnoredButton.Content = String.Format(Strings.Menu_FastFlagEditor_RemoveIgnored, count);
            RemoveIgnoredButton.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RemoveIgnoredButton_Click(object sender, RoutedEventArgs e)
        {
            var ignored = GetIgnoredFlags();

            var result = Frontend.ShowMessageBox(String.Format(Strings.Menu_FastFlagEditor_RemoveIgnored_Confirm, ignored.Count), MessageBoxImage.Question, MessageBoxButton.YesNo);

            if (result != MessageBoxResult.Yes)
                return;

            foreach (string flag in ignored)
                App.FastFlags.SetValue(flag, null);

            ReloadList();
        }

        private void ClearSearch(bool refresh = true)
        {
            SearchTextBox.Text = "";
            _searchFilter = "";

            if (refresh)
                ReloadList();
        }

        private void ShowAddDialog()
        {
            var dialog = new AddFastFlagDialog();
            dialog.ShowDialog();

            if (dialog.Result != MessageBoxResult.OK)
                return;

            AllTab.IsSelected = true;

            if (dialog.Tabs.SelectedIndex == 0)
                AddSingle(dialog.FlagNameTextBox.Text.Trim(), dialog.FlagValueTextBox.Text);
            else if (dialog.Tabs.SelectedIndex == 1)
                ImportJSON(dialog.JsonTextBox.Text);
        }

        private void AddSingle(string name, string value)
        {
            if (name.Length == 0)
                return;

            FastFlag? entry;

            if (App.FastFlags.GetValue(name) is null)
            {
                entry = new FastFlag
                {
                    Name = name,
                    Value = value
                };

                if (!name.Contains(_searchFilter))
                    ClearSearch();

                App.FastFlags.SetValue(entry.Name, entry.Value);

                _fastFlagList.Add(entry);
            }
            else
            {
                Frontend.ShowMessageBox(Strings.Menu_FastFlagEditor_AlreadyExists, MessageBoxImage.Information);

                bool refresh = false;

                if (!name.Contains(_searchFilter))
                {
                    ClearSearch(false);
                    refresh = true;
                }

                if (refresh)
                    ReloadList();

                entry = _fastFlagList.Where(x => x.Name == name).FirstOrDefault();
            }

            DataGrid.SelectedItem = entry;
            DataGrid.ScrollIntoView(entry);
        }

        private void ImportJSON(string json)
        {
            Dictionary<string, object>? list = null;

            json = json.Trim();

            if (!json.StartsWith('{'))
                json = '{' + json;

            if (!json.EndsWith('}'))
            {
                int lastIndex = json.LastIndexOf('}');

                if (lastIndex == -1)
                    json += '}';
                else
                    json = json.Substring(0, lastIndex+1);
            }

            try
            {
                var options = new JsonSerializerOptions
                {
                    ReadCommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true
                };

                list = JsonSerializer.Deserialize<Dictionary<string, object>>(json, options);

                if (list is null)
                    throw new Exception("JSON deserialization returned null");
            }
            catch (Exception ex)
            {
                Frontend.ShowMessageBox(                    
                    String.Format(Strings.Menu_FastFlagEditor_InvalidJSON, ex.Message),
                    MessageBoxImage.Error
                );

                ShowAddDialog();

                return;
            }

            var ignored = list.Keys.Where(RobloxFlagAllowlist.IsIgnored).ToList();

            if (ignored.Count > 0)
            {
                var result = Frontend.ShowMessageBox(
                    String.Format(Strings.Menu_FastFlagEditor_ImportIgnored, ignored.Count, list.Count),
                    MessageBoxImage.Question,
                    MessageBoxButton.YesNo
                );

                if (result == MessageBoxResult.Yes)
                {
                    foreach (string flag in ignored)
                        list.Remove(flag);
                }
            }

            if (list.Keys.Count(RobloxFlagAllowlist.IsIgnored) > 16)
            {
                var result = Frontend.ShowMessageBox(
                    Strings.Menu_FastFlagEditor_LargeConfig, 
                    MessageBoxImage.Warning,
                    MessageBoxButton.YesNo
                );

                if (result != MessageBoxResult.Yes)
                    return;
            }

            var conflictingFlags = App.FastFlags.Prop.Where(x => list.ContainsKey(x.Key)).Select(x => x.Key);
            bool overwriteConflicting = false;

            if (conflictingFlags.Any())
            {
                int count = conflictingFlags.Count();

                string message = String.Format(
                    Strings.Menu_FastFlagEditor_ConflictingImport,
                    count,
                    String.Join(", ", conflictingFlags.Take(25))
                );

                if (count > 25)
                    message += "...";

                var result = Frontend.ShowMessageBox(message, MessageBoxImage.Question, MessageBoxButton.YesNo);

                overwriteConflicting = result == MessageBoxResult.Yes;
            }

            foreach (var pair in list)
            {
                if (App.FastFlags.Prop.ContainsKey(pair.Key) && !overwriteConflicting)
                    continue;

                if (pair.Value is null)
                    continue;

                var val = pair.Value.ToString();

                if (val is null)
                    continue;

                App.FastFlags.SetValue(pair.Key, pair.Value);
            }

            ClearSearch();
        }

        private void Page_Loaded(object sender, RoutedEventArgs e) => ReloadAll();

        private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.OriginalSource == Tabs && IsLoaded)
                ReloadAll();
        }

        private void ReloadAll()
        {
            _allowedFlags.Refresh();
            _allowedFlags.Filter();
            ReloadList();
        }

        private void NumberBox_PreviewTextInput(object sender, TextCompositionEventArgs e) => e.Handled = !e.Text.All(Char.IsDigit);

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Utilities.ShellExecute(e.Uri.AbsoluteUri);
            e.Handled = true;
        }

        private void DataGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.Row.DataContext is not FastFlag entry)
                return;

            if (e.EditingElement is not TextBox textbox)
                return;

            if (e.EditAction != DataGridEditAction.Commit)
                return;

            if (e.Column == NameColumn)
            {
                string oldName = entry.Name;
                string newName = textbox.Text.Trim();

                if (newName == oldName)
                    return;

                if (newName.Length == 0)
                {
                    textbox.Text = oldName;
                    return;
                }

                if (App.FastFlags.GetValue(newName) is not null)
                {
                    Frontend.ShowMessageBox(Strings.Menu_FastFlagEditor_AlreadyExists, MessageBoxImage.Information);
                    e.Cancel = true;
                    textbox.Text = oldName;
                    return;
                }

                App.FastFlags.SetValue(oldName, null);
                App.FastFlags.SetValue(newName, entry.Value);

                entry.Name = textbox.Text = newName;
                UpdateCounts();
            }
            else if (e.Column == ValueColumn)
            {
                App.FastFlags.SetValue(entry.Name, textbox.Text);
            }
        }

        private void AddButton_Click(object sender, RoutedEventArgs e) => ShowAddDialog();

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            var tempList = new List<FastFlag>();

            foreach (FastFlag entry in DataGrid.SelectedItems)
                tempList.Add(entry);

            foreach (FastFlag entry in tempList)
            {
                App.FastFlags.SetValue(entry.Name, null);
                _fastFlagList.Remove(entry);
            }
        }

        private void ExportJSONButton_Click(object sender, RoutedEventArgs e)
        {
            string json = JsonSerializer.Serialize(App.FastFlags.Prop, new JsonSerializerOptions { WriteIndented = true });

            if (Utilities.CopyToClipboard(json))
                Frontend.ShowMessageBox(Strings.Menu_FastFlagEditor_JsonCopiedToClipboard, MessageBoxImage.Information);
        }

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is not TextBox textbox)
                return;

            _searchFilter = textbox.Text.Trim();
            _allowedFlags.Search = _searchFilter;
            ReloadList();
        }
    }
}
