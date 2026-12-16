namespace XClient.UI.ViewModels.Installer
{
    public class WelcomeViewModel : NotifyPropertyChangedViewModel
    {
        public string MainText => String.Format(
            Strings.Installer_Welcome_MainText,
            $"[github.com/{App.ProjectRepository}](https://github.com/{App.ProjectRepository})",
            $"[GitHub Releases]({App.ProjectDownloadLink})"
        );

        public bool CanContinue { get; set; } = false;
    }
}
