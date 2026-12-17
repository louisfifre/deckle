using System;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinRT.Interop;
using Deckle.Catalog;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Localization;

namespace Deckle.Settings;

public sealed class FolderLocationLine : IPathControl
{
    private const string Library = "Deckle.Settings";

    private readonly FolderPickerMode _mode;
    private readonly string _defaultPath;
    private readonly TextBlock? _pathText;
    private readonly TextBox? _pathBox;
    private readonly Button? _chooseButton;
    private readonly Button _openButton;
    private string _path = string.Empty;

    public SettingsCard Line { get; }
    public FrameworkElement Actions { get; }

    public event EventHandler? PathChanged;

    public FolderLocationLine(FolderPickerMode mode, string defaultPath)
    {
        _mode = mode;
        _defaultPath = defaultPath ?? string.Empty;

        Line = new SettingsCard { Header = Loc.GetFrom(Library, "FolderLocationLine_Location") };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Actions = actions;

        if (mode == FolderPickerMode.Editable)
        {
            _pathBox = new TextBox
            {
                MinWidth = 240,
                VerticalAlignment = VerticalAlignment.Center,
                PlaceholderText = _defaultPath,
            };
            _pathBox.LostFocus += (_, _) => CommitField();
            _pathBox.KeyDown += (_, e) =>
            {
                if (e.Key != Windows.System.VirtualKey.Enter) return;
                CommitField();
                e.Handled = true;
            };
            actions.Children.Add(_pathBox);
        }
        else
        {
            _pathText = new TextBlock
            {
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsTextSelectionEnabled = true,
            };
            Line.Description = _pathText;
        }

        if (mode != FolderPickerMode.OpenOnly)
        {
            _chooseButton = new Button { Content = Loc.GetFrom(Library, "FolderLocationLine_ChooseFolder") };
            _chooseButton.Click += ChooseButton_Click;
            actions.Children.Add(_chooseButton);
        }

        _openButton = new Button { Content = Loc.GetFrom(Library, "FolderLocationLine_Open") };
        _openButton.Click += OpenButton_Click;
        actions.Children.Add(_openButton);

        Line.Content = actions;
        ShowPath();
    }

    public void SetFolderName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;

        string folder = char.ToLower(name[0], System.Globalization.CultureInfo.CurrentCulture) + name[1..];
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_openButton,
            string.Format(Loc.GetFrom(Library, "FolderLocationLine_OpenNamed_Format"), folder));
        if (_chooseButton is not null)
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_chooseButton,
                string.Format(Loc.GetFrom(Library, "FolderLocationLine_ChooseFolderNamed_Format"), folder));
    }

    public string Path
    {
        get => _path;
        set
        {
            _path = value ?? string.Empty;
            ShowPath();
        }
    }

    private void ShowPath()
    {
        if (_pathBox is not null)
        {
            if (_pathBox.Text != _path) _pathBox.Text = _path;
            return;
        }

        string shown = string.IsNullOrEmpty(_path) ? _defaultPath : _path;
        _pathText!.Text = shown;
        ToolTipService.SetToolTip(_pathText, string.IsNullOrEmpty(shown) ? null : shown);
    }

    private void CommitField()
    {
        string typed = _pathBox!.Text;
        if (typed == _path) return;
        _path = typed;
        PathChanged?.Invoke(this, EventArgs.Empty);
    }

    // Use the Windows App SDK picker, not the UWP one: the UWP picker fails under elevation and needs InitializeWithWindow.
    private async void ChooseButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var window = SettingsHost.GetSettingsWindow?.Invoke()
                ?? throw new InvalidOperationException("Settings window not initialized");

            EmitFolderPickerAnchor(sender as FrameworkElement, window);

            var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(window.AppWindow.Id)
            {
                SuggestedStartLocation = Microsoft.Windows.Storage.Pickers.PickerLocationId.ComputerFolder,
            };

            var result = await picker.PickSingleFolderAsync();
            if (result is null) return;

            Path = result.Path;
            PathChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            DeckleSettingsUxSource.Log.FolderActionFailed("pick", ExceptionTypeName.Of(ex), ex.HResult, ex.Message);
        }
    }

    internal static void EmitFolderPickerAnchor(FrameworkElement? trigger, Microsoft.UI.Xaml.Window window)
    {
        if (trigger is null) { WindowingProbe.EmitPopupAnchored(IntPtr.Zero, "folder-picker", 0, 0, 0, 0); return; }

        IntPtr hwnd = WindowNative.GetWindowHandle(window);
        double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(hwnd));
        var transform = trigger.TransformToVisual(null);
        var pt = transform.TransformPoint(default);

        int parent_x = window.AppWindow.Position.X + (int)Math.Round(pt.X * scale);
        int parent_y = window.AppWindow.Position.Y + (int)Math.Round(pt.Y * scale);
        int parent_w = (int)Math.Round(trigger.ActualWidth  * scale);
        int parent_h = (int)Math.Round(trigger.ActualHeight * scale);

        WindowingProbe.EmitPopupAnchored(
            IntPtr.Zero, "folder-picker",
            parent_x, parent_y, parent_w, parent_h);
    }

    private void OpenButton_Click(object sender, RoutedEventArgs e)
    {
        string target = string.IsNullOrEmpty(Path) ? _defaultPath : Path;
        if (string.IsNullOrEmpty(target)) return;

        try
        {
            Directory.CreateDirectory(target);
            Process.Start(new ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            DeckleSettingsUxSource.Log.FolderActionFailed("open", ExceptionTypeName.Of(ex), ex.HResult, ex.Message);
        }
    }
}
