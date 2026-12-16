using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

namespace XClient.UI.ViewModels.Settings
{
    public class AccountItem
    {
        public SavedAccount Account { get; init; } = null!;

        public string Name => Account.DisplayName == Account.Username || string.IsNullOrEmpty(Account.DisplayName)
            ? Account.Username
            : $"{Account.DisplayName} (@{Account.Username})";

        public string? AvatarUrl { get; init; }

        public bool IsCurrent { get; init; }

        public Visibility CurrentVisibility => IsCurrent ? Visibility.Visible : Visibility.Collapsed;

        public bool CanSwitch => !IsCurrent;

        public ICommand SwitchCommand { get; init; } = null!;

        public ICommand RemoveCommand { get; init; } = null!;

        public bool IsAlt => Account.IsAlt;

        public string MoveText => IsAlt ? Strings.Menu_Accounts_MoveToMain : Strings.Menu_Accounts_MoveToAlts;

        public ICommand MoveCommand { get; init; } = null!;
    }

    public class AccountsViewModel : NotifyPropertyChangedViewModel
    {
        private bool _busy;
        private bool _loaded;

        private long? _currentId;
        private Dictionary<long, string?> _avatars = new();
        private string _status = "";

        public ObservableCollection<AccountItem> Accounts { get; } = new();

        public ObservableCollection<AccountItem> Alts { get; } = new();

        public Visibility EmptyVisibility => _loaded && Accounts.Count + Alts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public Visibility AccountsVisibility => Accounts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        public Visibility AltsVisibility => Alts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        public Visibility StatusVisibility => string.IsNullOrEmpty(Status) ? Visibility.Collapsed : Visibility.Visible;

        public bool IsIdle => !_busy;

        public string Status
        {
            get => _status;
            private set
            {
                _status = value;
                OnPropertyChanged(nameof(Status));
                OnPropertyChanged(nameof(StatusVisibility));
            }
        }

        public ICommand SaveCurrentCommand => new AsyncRelayCommand(() => Run(SaveCurrent));

        public ICommand AddAccountCommand => new AsyncRelayCommand(() => Run(AddAccount));

        public Task Load() => Run(Refresh);

        private async Task Run(Func<Task> action)
        {
            const string LOG_IDENT = "AccountsViewModel::Run";

            if (_busy)
                return;

            SetBusy(true);

            try
            {
                await action();
            }
            catch (InvalidOperationException) when (Utilities.IsRobloxRunning())
            {
                Status = Strings.Menu_Accounts_RobloxRunning;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                Status = Strings.Menu_Accounts_Failed;
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            OnPropertyChanged(nameof(IsIdle));
        }

        private async Task Refresh()
        {
            const string LOG_IDENT = "AccountsViewModel::Refresh";

            var accounts = AccountManager.Load();

            Show(accounts);

            try
            {
                _currentId = (await AccountManager.GetLoggedInUser())?.Id;

                if (Status == Strings.Menu_Accounts_LoginUnknown)
                    Status = "";
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                App.Logger.WriteException(LOG_IDENT, ex);

                _currentId = null;
                Status = Strings.Menu_Accounts_LoginUnknown;
            }

            foreach (var avatar in await GetAvatars(accounts.Select(x => x.UserId)))
                _avatars[avatar.Key] = avatar.Value;

            Show(accounts);
        }

        private void Show(List<SavedAccount> accounts)
        {
            Accounts.Clear();
            Alts.Clear();

            foreach (var account in accounts)
            {
                long id = account.UserId;

                var item = new AccountItem
                {
                    Account = account,
                    AvatarUrl = _avatars.GetValueOrDefault(id),
                    IsCurrent = id == _currentId,
                    SwitchCommand = new AsyncRelayCommand(() => Run(() => Switch(account))),
                    RemoveCommand = new AsyncRelayCommand(() => Run(() => Remove(account))),
                    MoveCommand = new AsyncRelayCommand(() => Run(() => Move(account)))
                };

                (account.IsAlt ? Alts : Accounts).Add(item);
            }

            _loaded = true;

            OnPropertyChanged(nameof(EmptyVisibility));
            OnPropertyChanged(nameof(AccountsVisibility));
            OnPropertyChanged(nameof(AltsVisibility));
        }

        private static async Task<Dictionary<long, string?>> GetAvatars(IEnumerable<long> ids)
        {
            const string LOG_IDENT = "AccountsViewModel::GetAvatars";

            if (!ids.Any())
                return new();

            try
            {
                var url = new Uri($"https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds={string.Join(",", ids)}&size=48x48&format=Png&isCircular=true");
                var response = await Http.GetJson<ApiArrayResponse<ThumbnailResponse>>(url);

                return response.Data.ToDictionary(x => x.TargetId, x => x.ImageUrl);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                return new();
            }
        }

        private async Task SaveCurrent()
        {
            var account = await AccountManager.SaveCurrent();

            await Refresh();
            Status = account is null ? Strings.Menu_Accounts_NotLoggedIn : string.Format(Strings.Menu_Accounts_Saved, account.Username);
        }

        private async Task AddAccount()
        {
            var dialog = new UI.Elements.Dialogs.AccountLoginDialog();
            dialog.ShowDialog();

            if (dialog.AuthCookie is null)
                return;

            var known = AccountManager.Load().Select(x => x.UserId).ToHashSet();
            var account = await AccountManager.AddFromAuthCookie(dialog.AuthCookie);

            await Refresh();

            if (account is null)
                Status = Strings.Menu_Accounts_SignIn_Failed;
            else if (known.Contains(account.UserId))
                Status = string.Format(Strings.Menu_Accounts_AlreadySaved, account.Username);
            else
                Status = string.Format(Strings.Menu_Accounts_Added, account.Username);
        }

        private async Task Switch(SavedAccount account)
        {
            bool switched = await AccountManager.SwitchTo(account.UserId);

            await Refresh();
            Status = string.Format(switched ? Strings.Menu_Accounts_Switched : Strings.Menu_Accounts_Expired, account.Username);
        }

        private async Task Move(SavedAccount account)
        {
            bool toAlts = !account.IsAlt;
            AccountManager.SetAlt(account.UserId, toAlts);

            await Refresh();
            Status = string.Format(
                toAlts ? Strings.Menu_Accounts_MovedToAlts : Strings.Menu_Accounts_MovedToMain,
                account.Username);
        }

        private async Task Remove(SavedAccount account)
        {
            var result = Frontend.ShowMessageBox(string.Format(Strings.Menu_Accounts_RemoveConfirm, account.Username), MessageBoxImage.Question, MessageBoxButton.YesNo);
            if (result != MessageBoxResult.Yes)
                return;

            AccountManager.Remove(account.UserId);

            await Refresh();
            Status = "";
        }
    }
}
