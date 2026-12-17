using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using WinRT.Interop;

namespace Deckle.Projects.Views;

public sealed partial class ProjectsWindow : Window, IProjectsHost
{
    private readonly nint _hwnd;
    private readonly ProjectsWorkspace _workspace;
    private readonly bool _ownsWorkspace;
    private readonly ProjectsContext _context;

    public ProjectsWindow(string moduleDirectory, ProjectsHooks hooks)
        : this(new ProjectsWorkspace(moduleDirectory), hooks, ownsWorkspace: true)
    {
    }

    public ProjectsWindow(ProjectsWorkspace workspace, ProjectsHooks hooks)
        : this(workspace, hooks, ownsWorkspace: false)
    {
    }

    private ProjectsWindow(ProjectsWorkspace workspace, ProjectsHooks hooks, bool ownsWorkspace)
    {
        _workspace = workspace;
        _ownsWorkspace = ownsWorkspace;
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);
        _context = new ProjectsContext(this, workspace, hooks);

        ApplyChrome();
        ApplyLabels();

        _workspace.Store.Changed += OnStoreChanged;
        Activated += OnActivated;
        Closed += OnClosed;

        AttachPane();
        RebuildPane();
        NavigateTo(new ProjectsTarget.Home());
    }

    public void ShowAndActivate()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } op) op.Restore();
        AppWindow.Show();
        Activate();
        NativeMethods.SetForegroundWindow(_hwnd);
        WindowingProbe.EmitWindowPositioned(_hwnd, "projects", "Center");
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _workspace.Store.Changed -= OnStoreChanged;
        Activated -= OnActivated;
        _page?.Dispose();
        _page = null;
        if (_ownsWorkspace) _workspace.Dispose();
    }

    DispatcherQueue IProjectsHost.Dispatcher => DispatcherQueue;

    XamlRoot? IProjectsHost.XamlRoot => Content?.XamlRoot;

    async Task<string?> IProjectsHost.PickFolderAsync()
    {
        try
        {
            var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(AppWindow.Id);
            var picked = await picker.PickSingleFolderAsync();
            return string.IsNullOrEmpty(picked?.Path) ? null : picked.Path;
        }
        catch (System.Runtime.InteropServices.COMException ex)
        {
            DeckleProjectsSource.Log.FolderPickFailed(ExceptionTypeName.Of(ex));
            return null;
        }
    }

    private void ApplyLabels()
    {
        AutomationProperties.SetName(Nav, ProjectsText.Get("Pane_Label"));
    }
}
