using System;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.Catalog;

public sealed partial class SettingsComposer
{
    private (FrameworkElement Content, Action? UpdateState) WrapWithReset(
        SettingsCard card, FrameworkElement valueControl, SettingDescriptor s,
        Func<string?>? describeDefault = null)
    {
        if (s.Default is null) return (valueControl, null);

        Button reset = BuildResetButton();

        WireReveal(card, reset);

        bool Dirty() => !DefaultEquals(s.GetValue(), s.Default!());
        _dirtyChecks.Add(Dirty);
        _resetActions.Add(() => Write(s, s.Default!()));

        reset.Click += (_, _) => Write(s, s.Default!());

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };
        content.Children.Add(reset);
        content.Children.Add(valueControl);

        string tooltip = ResolveResetTooltip(describeDefault);
        void UpdateState()
        {
            reset.IsEnabled = Dirty();
            LabelResetButton(reset, tooltip);
        }

        return (content, UpdateState);
    }

    private static Button BuildResetButton() => new()
    {
        Style = Application.Current.Resources["SubtleButtonStyle"] as Style,
        Width = 32,
        Height = 32,
        Padding = new Thickness(0),
        VerticalAlignment = VerticalAlignment.Center,
        Opacity = 0,
        Content = new FontIcon { Glyph = Glyphs.Reset, FontSize = 14 },
    };

    private static void LabelResetButton(Button reset, string tooltip)
    {
        ToolTipService.SetToolTip(reset, tooltip);
        AutomationProperties.SetName(reset, tooltip);
    }

    private static void WireReveal(FrameworkElement host, Button button)
    {
        bool pointerOver = false, focused = false;
        void Update() => button.Opacity = pointerOver || focused ? 1 : 0;
        host.PointerEntered += (_, _) => { pointerOver = true; Update(); };
        host.PointerExited += (_, _) => { pointerOver = false; Update(); };
        button.GotFocus += (_, _) => { focused = true; Update(); };
        button.LostFocus += (_, _) => { focused = false; Update(); };
    }

    private string ResolveResetTooltip(Func<string?>? describeDefault = null)
    {
        string? value = describeDefault?.Invoke();
        return value is null
            ? Loc.Get("SettingsComposer_ResetToDefault")
            : Loc.Format("SettingsComposer_ResetTo", value);
    }

    private string DescribeToggleDefault(SettingDescriptor s)
        => Loc.Get(AsBool(s.Default!()) ? "SettingsComposer_ValueOn" : "SettingsComposer_ValueOff");

    private static void ApplyReactiveState(Control control, SettingDescriptor s)
    {
        if (s.EnabledWhen is not null) control.IsEnabled = s.EnabledWhen();
        if (s.VisibleWhen is not null)
            control.Visibility = s.VisibleWhen() ? Visibility.Visible : Visibility.Collapsed;
    }

    private string ResolveHeader(string labelKey)
        => _module is null ? Loc.Get($"{labelKey}/Header") : Loc.GetFrom(_module, $"{labelKey}/Header");

    private string? ResolveDescription(string labelKey)
        => _module is null ? null : Loc.GetFromOptional(_module, $"{labelKey}/Description");

    private string ResolveOptionLabel(string labelKey)
        => _module is null ? Loc.Get($"{labelKey}/Content") : Loc.GetFrom(_module, $"{labelKey}/Content");

    private static IconElement? BuildIcon(string? glyph)
        => string.IsNullOrEmpty(glyph) ? null : new FontIcon { Glyph = glyph };

    private static bool AsBool(object? value) => value is bool b && b;
    private static double AsDouble(object? value) => value is double d ? d : 0d;
    private static string AsString(object? value) => value as string ?? string.Empty;

    private const int FoldValueLimit = 44;

    private static TextBlock BuildFoldValue() => new()
    {
        Style = Application.Current.Resources["BodyTextBlockStyle"] as Style,
        Foreground = SecondaryBrush(),
        VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.NoWrap,
        IsTextSelectionEnabled = false,
    };

    private static void ShowFoldValue(TextBlock block, string? text)
    {
        text ??= string.Empty;
        block.Text = text.Length <= FoldValueLimit ? text : "…" + text[^(FoldValueLimit - 1)..];
        block.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static Microsoft.UI.Xaml.Media.Brush? SecondaryBrush()
        => Application.Current.Resources["TextFillColorSecondaryBrush"] as Microsoft.UI.Xaml.Media.Brush;
}
