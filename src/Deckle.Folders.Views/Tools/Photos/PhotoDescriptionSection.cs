using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal sealed class PhotoDescriptionSection
{
    private readonly PhotoDescriptions _descriptions;
    private readonly PhotoFile _photo;
    private readonly StackPanel _root = new() { Spacing = 8 };
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private int _showVersion;
    private bool _listening;

    public PhotoDescriptionSection(PhotoDescriptions descriptions, PhotoFile photo)
    {
        _descriptions = descriptions;
        _photo = photo;
        _root.Loaded += (_, _) =>
        {
            if (_listening) return;
            _listening = true;
            _descriptions.PhotoChanged += OnPhotoChanged;
            _ = ShowAsync();
        };
        _root.Unloaded += (_, _) =>
        {
            _listening = false;
            _descriptions.PhotoChanged -= OnPhotoChanged;
        };
        _ = ShowAsync();
    }

    public UIElement Element => _root;

    private void OnPhotoChanged(string path)
    {
        if (!FolderPaths.Comparer.Equals(path, _photo.Path)) return;
        _dispatcher.TryEnqueue(() => _ = ShowAsync());
    }

    private async Task ShowAsync()
    {
        int version = ++_showVersion;
        if (_photo.IsVideo)
        {
            ShowVideo();
            return;
        }
        PhotoDescriptionState state = _descriptions.StateOf(_photo);

        PhotoDescriptionFailure? failure = state.Failure;
        if (state is { Description: null, InProgress: false, Failure: null })
            failure = await _descriptions.ReadinessAsync();
        if (version != _showVersion) return;

        _root.Children.Clear();
        if (state.InProgress)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            line.Children.Add(new ProgressRing { IsActive = true, Width = 16, Height = 16 });
            line.Children.Add(Caption(FoldersText.Get("Photos_Description_InProgress"), secondary: false));
            _root.Children.Add(line);
            _root.Children.Add(Buttons(Command("Photos_Description_Stop", () => _descriptions.Stop(_photo))));
        }
        else if (state.Description is { } description)
        {
            _root.Children.Add(new TextBlock
            {
                Text = description.Text,
                Style = Resource<Style>("BodyTextBlockStyle"),
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true,
            });
            _root.Children.Add(Caption(FoldersText.Get("Photos_Description_WrittenBy"), secondary: true));
            _root.Children.Add(Buttons(Command("Photos_Description_Again", Describe)));
        }
        else if (failure is { } f)
        {
            _root.Children.Add(Caption(PhotoDescriptionText.Failure(f), secondary: false));
            _root.Children.Add(Buttons(FailureCommands(f)));
        }
        else
        {
            _root.Children.Add(Caption(FoldersText.Get("Photos_Description_None"), secondary: true));
            _root.Children.Add(Buttons(Command("Photos_Description_DescribeOne", Describe)));
        }
    }

    private void ShowVideo()
    {
        _root.Children.Clear();
        _root.Children.Add(Caption(FoldersText.Get("Photos_Description_NoneVideo"), secondary: true));
        Button button = Command("Photos_Description_DescribeOne", Describe);
        button.IsEnabled = false;
        ToolTipService.SetToolTip(button, FoldersText.Get("Photos_Description_VideoNotDescribed"));
        _root.Children.Add(Buttons(button));
    }

    private Button[] FailureCommands(PhotoDescriptionFailure failure)
    {
        var commands = new List<Button>();
        if (PhotoDescriptionText.CanRetry(failure))
            commands.Add(Command(failure == PhotoDescriptionFailure.Stopped
                ? "Photos_Description_DescribeOne" : "Photos_Description_Retry", Describe));
        if (PhotoDescriptionResult.IsSetupFailure(failure) && _descriptions.OpenSettings is { } open)
            commands.Add(Command("Photos_Description_Settings", open));
        return [.. commands];
    }

    private void Describe() => _ = _descriptions.DescribeAsync(_photo);

    private static StackPanel Buttons(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (Button button in buttons) row.Children.Add(button);
        return row;
    }

    private static Button Command(string key, Action click)
    {
        string text = FoldersText.Get(key);
        var button = new Button { Content = text };
        AutomationProperties.SetName(button, text);
        button.Click += (_, _) => click();
        return button;
    }

    private static TextBlock Caption(string text, bool secondary)
    {
        var block = new TextBlock
        {
            Text = text,
            Style = Resource<Style>("CaptionTextBlockStyle"),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (secondary) block.Foreground = Resource<Brush>("TextFillColorSecondaryBrush");
        return block;
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}

internal static class PhotoDescriptionText
{
    public static string Failure(PhotoDescriptionFailure failure) =>
        FoldersText.Get("Photos_DescriptionFailure_" + failure);

    public static bool CanRetry(PhotoDescriptionFailure failure) => failure is not (
        PhotoDescriptionFailure.NoModelChosen or
        PhotoDescriptionFailure.EndpointNotLocal or
        PhotoDescriptionFailure.ImagesNotSupported);
}
