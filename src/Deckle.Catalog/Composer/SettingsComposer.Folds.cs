using System;
using System.Collections.Generic;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.Catalog;

public sealed partial class SettingsComposer
{
    private SettingsExpander BuildGroup(SettingDescriptor s)
    {
        var args = (GroupArgs)s.Args!;

        var expander = new SettingsExpander { Header = ResolveHeader(s.LabelKey), Tag = s.LabelKey };

        expander.Description = ResolveDescription(s.LabelKey);

        IconElement? icon = BuildIcon(s.Glyph);
        if (icon is not null) expander.HeaderIcon = icon;

        var master = new ToggleSwitch { IsOn = AsBool(s.GetValue()) };
        WireToggle(master, s);

        bool MasterOn() => AsBool(s.GetValue());

        var defaultedChildren = new List<SettingDescriptor>();

        foreach (SettingDescriptor child in args.Children)
        {
            if (child.Kind is SettingKind.Group or SettingKind.Section)
                throw new NotSupportedException(
                    "A Group's children must be leaf settings — folds never nest.");
            if (child.IsAdvanced && !_showAdvanced) continue;

            if (child.Default is not null) defaultedChildren.Add(child);

            Func<bool>? childVisible = child.VisibleWhen;
            SettingDescriptor gated = child with
            {
                VisibleWhen = () => MasterOn() && (childVisible?.Invoke() ?? true),
            };
            AddFoldChild(card => expander.Items.Add(card), gated);
        }

        Action? updateGroupReset = null;
        bool groupHasDefault = s.Default is not null || defaultedChildren.Count > 0;
        if (groupHasDefault)
        {
            Button reset = BuildResetButton();
            WireReveal(expander, reset);

            bool GroupDirty()
            {
                if (s.Default is not null && !DefaultEquals(s.GetValue(), s.Default())) return true;
                foreach (SettingDescriptor child in defaultedChildren)
                    if (!DefaultEquals(child.GetValue(), child.Default!())) return true;
                return false;
            }

            void ResetGroup()
            {
                if (s.Default is not null) Write(s, s.Default());
                foreach (SettingDescriptor child in defaultedChildren)
                    Write(child, child.Default!());
            }

            _dirtyChecks.Add(GroupDirty);
            _resetActions.Add(ResetGroup);
            reset.Click += (_, _) => ResetGroup();

            var header = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                VerticalAlignment = VerticalAlignment.Center,
            };
            header.Children.Add(reset);
            header.Children.Add(master);
            expander.Content = header;

            string tooltip = ResolveResetTooltip();
            updateGroupReset = () =>
            {
                reset.IsEnabled = GroupDirty();
                LabelResetButton(reset, tooltip);
            };
        }
        else
        {
            expander.Content = master;
        }

        _refreshers.Add(() =>
        {
            bool value = AsBool(s.GetValue());
            if (master.IsOn != value) master.IsOn = value;
            updateGroupReset?.Invoke();
            ApplyReactiveState(expander, s);
        });

        return expander;
    }

    private SettingsExpander BuildSection(SettingDescriptor s)
    {
        var args = (SectionArgs)s.Args!;

        var expander = new SettingsExpander { Header = ResolveHeader(s.LabelKey), Tag = s.LabelKey };

        expander.Description = ResolveDescription(s.LabelKey);

        IconElement? icon = BuildIcon(s.Glyph);
        if (icon is not null) expander.HeaderIcon = icon;

        var defaultedChildren = new List<SettingDescriptor>();

        TextBlock? valueText = args.Value is null ? null : BuildFoldValue();
        if (valueText is not null) ShowFoldValue(valueText, args.Value!());

        foreach (SettingDescriptor child in args.Children)
        {
            if (child.Kind is SettingKind.Group or SettingKind.Section)
                throw new NotSupportedException(
                    "A Section's children must be leaf settings — folds never nest.");
            if (child.IsAdvanced && !_showAdvanced) continue;

            if (child.Default is not null) defaultedChildren.Add(child);

            AddFoldChild(card => expander.Items.Add(card), child);
        }

        Action? updateSectionReset = null;
        if (defaultedChildren.Count > 0)
        {
            Button reset = BuildResetButton();
            WireReveal(expander, reset);

            bool SectionDirty()
            {
                foreach (SettingDescriptor child in defaultedChildren)
                    if (!DefaultEquals(child.GetValue(), child.Default!())) return true;
                return false;
            }

            void ResetSection()
            {
                foreach (SettingDescriptor child in defaultedChildren)
                    Write(child, child.Default!());
            }

            _dirtyChecks.Add(SectionDirty);
            _resetActions.Add(ResetSection);
            reset.Click += (_, _) => ResetSection();

            expander.Content = valueText is null
                ? reset
                : new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 12,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { valueText, reset },
                };

            string tooltip = ResolveResetTooltip();
            updateSectionReset = () =>
            {
                reset.IsEnabled = SectionDirty();
                LabelResetButton(reset, tooltip);
            };
        }

        if (valueText is not null && defaultedChildren.Count == 0) expander.Content = valueText;

        if (updateSectionReset is not null || valueText is not null
            || s.EnabledWhen is not null || s.VisibleWhen is not null)
        {
            _refreshers.Add(() =>
            {
                if (valueText is not null) ShowFoldValue(valueText, args.Value!());
                updateSectionReset?.Invoke();
                ApplyReactiveState(expander, s);
            });
        }

        return expander;
    }

    private SettingsExpander BuildMode(SettingDescriptor s)
    {
        var args = (ModeArgs)s.Args!;
        var choice = new ChoiceArgs(args.Options);

        var expander = new SettingsExpander { Header = ResolveHeader(s.LabelKey), Tag = s.LabelKey };

        expander.Description = ResolveDescription(s.LabelKey);

        IconElement? icon = BuildIcon(s.Glyph);
        if (icon is not null) expander.HeaderIcon = icon;

        var combo = new ComboBox { MinWidth = 160, VerticalAlignment = VerticalAlignment.Center };
        foreach (ChoiceOption option in args.Options)
            combo.Items.Add(new ComboBoxItem { Content = ResolveOptionLabel(option.LabelKey) });
        combo.SelectedIndex = IndexOfValue(choice, s.GetValue());

        combo.SelectionChanged += (_, _) =>
        {
            if (_syncingFromModel) return;
            if (combo.SelectedIndex < 0) return;
            Write(s, args.Options[combo.SelectedIndex].Value);
        };

        var defaultedChildren = new List<SettingDescriptor>();
        var childCards = new List<SettingsCard>();

        foreach (SettingDescriptor child in args.Children)
        {
            if (child.Kind is SettingKind.Group or SettingKind.Section or SettingKind.Mode)
                throw new NotSupportedException(
                    "A Mode's children must be leaf settings — folds never nest.");
            if (child.IsAdvanced && !_showAdvanced) continue;

            if (child.Default is not null) defaultedChildren.Add(child);

            bool first = true;
            AddFoldChild(card =>
            {
                expander.Items.Add(card);
                if (first) childCards.Add(card);
                first = false;
            }, child);
        }

        var nothingToSet = new SettingsCard
        {
            Description = Loc.Get("SettingsComposer_ModeNothingToSet"),
            Visibility = Visibility.Collapsed,
        };
        expander.Items.Add(nothingToSet);

        Action? updateReset = null;
        bool hasReset = s.Default is not null || defaultedChildren.Count > 0;
        if (hasReset)
        {
            Button reset = BuildResetButton();
            WireReveal(expander, reset);

            bool ModeDirty()
            {
                if (s.Default is not null && !DefaultEquals(s.GetValue(), s.Default())) return true;
                foreach (SettingDescriptor child in defaultedChildren)
                    if (!DefaultEquals(child.GetValue(), child.Default!())) return true;
                return false;
            }

            void ResetMode()
            {
                foreach (SettingDescriptor child in defaultedChildren)
                    Write(child, child.Default!());
                if (s.Default is not null) Write(s, s.Default());
            }

            _dirtyChecks.Add(ModeDirty);
            _resetActions.Add(ResetMode);
            reset.Click += (_, _) => ResetMode();

            var header = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                VerticalAlignment = VerticalAlignment.Center,
            };
            header.Children.Add(reset);
            header.Children.Add(combo);
            expander.Content = header;

            string tooltip = ResolveResetTooltip(
                () => s.Default is null ? null : DefaultValueText.Choice(choice, s.Default(), ResolveOptionLabel));
            updateReset = () =>
            {
                reset.IsEnabled = ModeDirty();
                LabelResetButton(reset, tooltip);
            };
        }
        else
        {
            expander.Content = combo;
        }

        _refreshers.Add(() =>
        {
            int index = IndexOfValue(choice, s.GetValue());
            if (combo.SelectedIndex != index) combo.SelectedIndex = index;

            bool anyVisible = false;
            foreach (SettingsCard card in childCards)
                if (card.Visibility == Visibility.Visible) { anyVisible = true; break; }
            nothingToSet.Visibility = anyVisible ? Visibility.Collapsed : Visibility.Visible;

            updateReset?.Invoke();
            ApplyReactiveState(expander, s);
        });

        return expander;
    }

    private void AddFoldChild(Action<SettingsCard> place, SettingDescriptor child)
    {
        SettingsCard card = BuildCard(child);
        place(card);

        if (!HasAdvisory(child)) return;

        var info = new InfoBar
        {
            Severity = InfoBarSeverity.Warning,
            IsClosable = false,
            IsOpen = false,
        };

        var noteRow = new SettingsCard
        {
            Content = info,
            Background = null,
            BorderThickness = new Thickness(0),
        };
        place(noteRow);

        void Refresh()
        {
            string? message = ResolveAdvisory(child);
            if (message is null)
            {
                info.IsOpen = false;
            }
            else
            {
                info.Message = message;
                info.IsOpen = true;
            }

            noteRow.Visibility = message is null ? Visibility.Collapsed : card.Visibility;
        }

        _refreshers.Add(Refresh);
        _advisoryRefreshers[child] = Refresh;
    }
}

