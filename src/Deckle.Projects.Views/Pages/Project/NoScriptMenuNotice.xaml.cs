using Deckle.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Deckle.Projects.Views;

internal sealed partial class NoScriptMenuNotice : UserControl
{
    private static readonly TimeSpan CopiedFor = TimeSpan.FromSeconds(2);

    private DispatcherQueueTimer? _timer;

    public NoScriptMenuNotice()
    {
        InitializeComponent();
        SentenceText.Text = ProjectsText.Get("Pinned_NoMenu");
        CopyIcon.Glyph = ProjectsGlyphs.Copy;
        CopyLabel.Text = ProjectsText.Get("Pinned_CopyInstall");

        ToolTipService.SetToolTip(CopyLink, DeckleScriptsInstall.Command);
        Unloaded += (_, _) => _timer?.Stop();
    }

    public HyperlinkButton Link => CopyLink;

    public string LinkText => CopyLabel.Text;

    public void Copy()
    {
        try
        {
            var package = new DataPackage();
            package.SetText(DeckleScriptsInstall.Command);
            Clipboard.SetContent(package);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            DeckleProjectsSource.Log.ProjectsPageFailed("project", ExceptionTypeName.Of(ex));
            return;
        }

        CopyLabel.Text = ProjectsText.Get("Pinned_Copied");
        _timer ??= CreateTimer();
        _timer.Stop();
        _timer.Start();
    }

    private DispatcherQueueTimer CreateTimer()
    {
        DispatcherQueueTimer timer = DispatcherQueue.CreateTimer();
        timer.Interval = CopiedFor;
        timer.IsRepeating = false;
        timer.Tick += (_, _) => CopyLabel.Text = ProjectsText.Get("Pinned_CopyInstall");
        return timer;
    }

    private void OnCopyClick(object sender, RoutedEventArgs e) => Copy();
}
