using System;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Catalog;

public sealed partial class SettingsComposer
{
    private SettingsExpander BuildPathExpander(SettingDescriptor s)
    {
        var expander = new SettingsExpander { Header = ResolveHeader(s.LabelKey), Tag = s.LabelKey };

        expander.Description = ResolveDescription(s.LabelKey);

        IconElement? icon = BuildIcon(s.Glyph);
        if (icon is not null) expander.HeaderIcon = icon;

        expander.Items.Add(BuildPathLine(s, expander));

        var args = (PathArgs)s.Args!;
        if (args.ShowValue)
        {
            TextBlock valueText = BuildFoldValue();
            string Shown()
            {
                string path = AsString(s.GetValue());
                return path.Length > 0 ? path : args.DefaultPath?.Invoke() ?? string.Empty;
            }
            ShowFoldValue(valueText, Shown());
            expander.Content = valueText;
            _refreshers.Add(() => ShowFoldValue(valueText, Shown()));
        }
        return expander;
    }

    private SettingsCard BuildPathLine(SettingDescriptor s, Control? stateTarget = null)
    {
        var args = (PathArgs)s.Args!;

        if (PathControlFactory is null)
            throw new InvalidOperationException(
                "SettingsComposer.PathControlFactory is not wired — the host must " +
                "register the folder-picker control before a Path setting is composed.");

        IPathControl picker = PathControlFactory(args);
        picker.SetFolderName(ResolveHeader(s.LabelKey));
        SettingsCard line = picker.Line;
        if (stateTarget is null) line.Tag = s.LabelKey;

        picker.Path = AsString(s.GetValue());

        picker.PathChanged += (_, _) =>
        {
            if (_syncingFromModel) return;
            Write(s, picker.Path);
        };

        FrameworkElement actions = picker.Actions;
        line.Content = null;
        (FrameworkElement content, Action? updateReset) = WrapWithReset(line, actions, s,
            () => DefaultValueText.Text(AsString(s.Default!())));
        line.Content = content;

        _refreshers.Add(() =>
        {
            string value = AsString(s.GetValue());
            if (picker.Path != value) picker.Path = value;
            updateReset?.Invoke();
            ApplyReactiveState(stateTarget ?? line, s);
        });

        return line;
    }

    private static void HostVertically(SettingsCard card)
    {
        card.ContentAlignment = ContentAlignment.Vertical;
        card.HorizontalContentAlignment = HorizontalAlignment.Stretch;
    }

    private (FrameworkElement Content, Action? UpdateState) WrapWithTrailingReset(
        SettingsCard card, FrameworkElement content, SettingDescriptor s,
        Func<string?>? describeDefault = null,
        Func<bool>? extraDirty = null,
        Action? extraReset = null,
        Panel? resetHost = null)
    {
        if (s.Default is null && extraReset is null) return (content, null);

        Button reset = BuildResetButton();

        WireReveal(card, reset);

        bool Dirty() =>
            (s.Default is not null && !DefaultEquals(s.GetValue(), s.Default!()))
            || (extraDirty?.Invoke() ?? false);
        void Reset()
        {
            extraReset?.Invoke();
            if (s.Default is not null) Write(s, s.Default!());
        }
        _dirtyChecks.Add(Dirty);
        _resetActions.Add(Reset);

        reset.Click += (_, _) => Reset();

        string tooltip = ResolveResetTooltip(describeDefault);
        void Update()
        {
            reset.IsEnabled = Dirty();
            LabelResetButton(reset, tooltip);
        }

        if (resetHost is not null)
        {
            resetHost.Children.Add(reset);
            return (content, Update);
        }

        var grid = new Grid { ColumnSpacing = 4 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(content, 0);
        Grid.SetColumn(reset, 1);
        grid.Children.Add(content);
        grid.Children.Add(reset);

        return (grid, Update);
    }

    private void BuildEditor(SettingsCard card, SettingDescriptor s)
    {
        var args = (EditorArgs)s.Args!;

        HostVertically(card);

        FrameworkElement element = args.Build();
        (FrameworkElement content, Action? updateReset) = WrapWithTrailingReset(card, element, s);
        card.Content = content;

        _refreshers.Add(() =>
        {
            updateReset?.Invoke();
            ApplyReactiveState(card, s);
        });
    }

    private void BuildText(SettingsCard card, SettingDescriptor s)
    {
        var args = (TextArgs)s.Args!;

        var box = new TextBox
        {
            VerticalAlignment = VerticalAlignment.Center,
            Text = AsString(s.GetValue()),
        };

        if (!string.IsNullOrEmpty(args.Placeholder)) box.PlaceholderText = args.Placeholder;
        if (args.MaxLength is int max) box.MaxLength = max;

        if (args.Multiline)
        {
            box.AcceptsReturn = true;
            box.TextWrapping = TextWrapping.Wrap;
            box.MinHeight = 72;
            box.MaxHeight = 160;
            HostVertically(card);
        }
        else
        {
            box.MinWidth = 200;
        }

        object? textBeforeEdit = null;
        box.GotFocus += (_, _) => textBeforeEdit = s.GetValue();
        box.LostFocus += (_, _) => LogChange(s, textBeforeEdit, s.GetValue());
        box.TextChanged += (_, _) =>
        {
            if (_syncingFromModel) return;
            s.SetValue(box.Text);
        };

        (FrameworkElement content, Action? updateReset) = WrapWithReset(card, box, s,
            () => DefaultValueText.Text(AsString(s.Default!())));
        card.Content = content;

        _refreshers.Add(() =>
        {
            string value = AsString(s.GetValue());
            if (box.Text != value) box.Text = value;
            updateReset?.Invoke();
            ApplyReactiveState(card, s);
        });
    }

    private void BuildChoice(SettingsCard card, SettingDescriptor s)
    {
        var args = (ChoiceArgs)s.Args!;

        if (args.Radio) BuildRadio(card, s, args);
        else BuildCombo(card, s, args);
    }

    private void BuildCombo(SettingsCard card, SettingDescriptor s, ChoiceArgs args)
    {
        var combo = new ComboBox { MinWidth = 160 };
        foreach (ChoiceOption option in args.Options)
            combo.Items.Add(new ComboBoxItem { Content = ResolveOptionLabel(option.LabelKey) });
        combo.SelectedIndex = IndexOfValue(args, s.GetValue());

        combo.SelectionChanged += (_, _) =>
        {
            if (_syncingFromModel) return;
            if (combo.SelectedIndex < 0) return;
            Write(s, args.Options[combo.SelectedIndex].Value);
        };

        (FrameworkElement content, Action? updateReset) = WrapWithReset(card, combo, s,
            () => DefaultValueText.Choice(args, s.Default!(), ResolveOptionLabel));
        card.Content = content;

        _refreshers.Add(() =>
        {
            int index = IndexOfValue(args, s.GetValue());
            if (combo.SelectedIndex != index) combo.SelectedIndex = index;
            updateReset?.Invoke();
            ApplyReactiveState(card, s);
        });
    }

    private void BuildRadio(SettingsCard card, SettingDescriptor s, ChoiceArgs args)
    {
        var radio = new RadioButtons();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(radio, ResolveHeader(s.LabelKey));
        foreach (ChoiceOption option in args.Options)
            radio.Items.Add(ResolveOptionLabel(option.LabelKey));
        radio.SelectedIndex = IndexOfValue(args, s.GetValue());

        radio.SelectionChanged += (_, _) =>
        {
            if (_syncingFromModel) return;
            if (radio.SelectedIndex < 0) return;
            Write(s, args.Options[radio.SelectedIndex].Value);
        };

        HostVertically(card);

        (FrameworkElement content, Action? updateReset) = WrapWithTrailingReset(card, radio, s,
            () => DefaultValueText.Choice(args, s.Default!(), ResolveOptionLabel));
        card.Content = content;

        _refreshers.Add(() =>
        {
            int index = IndexOfValue(args, s.GetValue());
            if (radio.SelectedIndex != index) radio.SelectedIndex = index;
            updateReset?.Invoke();
            ApplyReactiveState(card, s);
        });
    }

    private static int IndexOfValue(ChoiceArgs args, object? value)
    {
        for (int i = 0; i < args.Options.Count; i++)
            if (Equals(args.Options[i].Value, value)) return i;
        return -1;
    }
}

