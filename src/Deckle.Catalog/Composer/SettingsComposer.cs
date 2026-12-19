using System;
using System.Collections.Generic;
using System.ComponentModel;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Catalog;

public sealed partial class SettingsComposer
{
    private readonly Panel _host;
    private readonly INotifyPropertyChanged? _source;

    private readonly string? _module;

    private readonly List<Action> _refreshers = new();

    private readonly List<Func<bool>> _dirtyChecks = new();
    private readonly List<Action> _resetActions = new();

    private bool _syncingFromModel;

    private bool _showAdvanced = true;

    public static Func<PathArgs, IPathControl>? PathControlFactory { get; set; }

    public SettingsComposer(Panel host, INotifyPropertyChanged? source)
    {
        _host = host;
        _source = source;
        _module = source?.GetType().Assembly.GetName().Name;
    }

    public void Compose(IReadOnlyList<SettingDescriptor> settings, bool showAdvanced = true, bool inFold = false)
    {
        _showAdvanced = showAdvanced;

        foreach (SettingDescriptor s in settings)
        {
            if (s.IsAdvanced && !showAdvanced) continue;
            if (inFold)
            {
                if (s.Kind is SettingKind.Group or SettingKind.Section or SettingKind.Mode)
                    throw new NotSupportedException(
                        "A fold's children must be leaf settings — folds never nest.");
                AddFoldChild(card => _host.Children.Add(card), s);
            }
            else
            {
                _host.Children.Add(BuildElement(s));
            }
        }

        if (_source is not null && _refreshers.Count > 0)
            _source.PropertyChanged += OnSourceChanged;

        RefreshAll();
    }

    private void OnSourceChanged(object? sender, PropertyChangedEventArgs e) => RefreshAll();

    private void RefreshAll()
    {
        _syncingFromModel = true;
        try
        {
            foreach (Action refresh in _refreshers) refresh();
        }
        finally
        {
            _syncingFromModel = false;
        }

        DirtyChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? DirtyChanged;

    public bool IsDirty()
    {
        foreach (Func<bool> dirty in _dirtyChecks)
            if (dirty()) return true;
        return false;
    }

    public void ResetAll()
    {
        foreach (Action reset in _resetActions) reset();
    }

    private static bool DefaultEquals(object? a, object? b)
    {
        if (a is double da && b is double db)
            return Math.Abs(da - db) <= 1e-9;
        return Equals(a, b);
    }

    private FrameworkElement BuildElement(SettingDescriptor s)
    {
        if (s.Kind is SettingKind.Group or SettingKind.Mode)
        {
            SettingsExpander fold = s.Kind == SettingKind.Group ? BuildGroup(s) : BuildMode(s);
            return HasAdvisory(s) ? WrapWithAdvisory(fold, s) : fold;
        }
        if (s.Kind == SettingKind.Section) return BuildSection(s);

        Control element = s.Kind == SettingKind.Path ? BuildPathExpander(s) : BuildCard(s);
        return HasAdvisory(s) ? WrapWithAdvisory(element, s) : element;
    }

    private readonly Dictionary<SettingDescriptor, Func<string?>> _kindAdvisories = new();

    private readonly Dictionary<SettingDescriptor, Action> _advisoryRefreshers = new();

    private bool HasAdvisory(SettingDescriptor s)
        => s.Advisory is not null || _kindAdvisories.ContainsKey(s);

    private string? ResolveAdvisory(SettingDescriptor s)
    {
        string? kind = _kindAdvisories.TryGetValue(s, out Func<string?>? k) ? k() : null;
        string? own = s.Advisory?.Invoke();
        if (kind is null) return own;
        if (own is null) return kind;
        return kind + "\n" + own;
    }

    private void RefreshAdvisory(SettingDescriptor s)
    {
        if (_advisoryRefreshers.TryGetValue(s, out Action? refresh)) refresh();
    }

    private FrameworkElement WrapWithAdvisory(Control card, SettingDescriptor s)
    {
        var info = new InfoBar
        {
            Severity = InfoBarSeverity.Warning,
            IsClosable = false,
            IsOpen = false,
        };

        var container = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 4,
        };
        container.Children.Add(card);
        container.Children.Add(info);

        void Refresh()
        {
            string? message = ResolveAdvisory(s);
            if (message is null)
            {
                info.IsOpen = false;
            }
            else
            {
                info.Message = message;
                info.IsOpen = true;
            }

            container.Visibility = card.Visibility;
        }

        _refreshers.Add(Refresh);
        _advisoryRefreshers[s] = Refresh;

        return container;
    }

    private SettingsCard BuildCard(SettingDescriptor s)
    {
        if (s.Kind == SettingKind.Path) return BuildPathLine(s);

        var card = new SettingsCard { Header = ResolveHeader(s.LabelKey), Tag = s.LabelKey };

        card.Description = ResolveDescription(s.LabelKey);

        IconElement? icon = BuildIcon(s.Glyph);
        if (icon is not null) card.HeaderIcon = icon;

        switch (s.Kind)
        {
            case SettingKind.Toggle:
                BuildToggle(card, s);
                break;
            case SettingKind.Magnitude:
                BuildMagnitude(card, s);
                break;
            case SettingKind.Choice:
                BuildChoice(card, s);
                break;
            case SettingKind.Text:
                BuildText(card, s);
                break;
            case SettingKind.Editor:
                BuildEditor(card, s);
                break;
            case SettingKind.Hotkey:
                BuildHotkey(card, s);
                break;
            case SettingKind.Curve:
                BuildCurve(card, s);
                break;
            default:
                throw new NotSupportedException(
                    $"SettingKind.{s.Kind} has no composer yet — add it when a setting needs it.");
        }

        return card;
    }

    private void BuildToggle(SettingsCard card, SettingDescriptor s)
    {
        var toggle = new ToggleSwitch { IsOn = AsBool(s.GetValue()) };
        WireToggle(toggle, s);

        (FrameworkElement content, Action? updateReset) =
            WrapWithReset(card, toggle, s, () => DescribeToggleDefault(s));
        card.Content = content;

        _refreshers.Add(() =>
        {
            bool value = AsBool(s.GetValue());
            if (toggle.IsOn != value) toggle.IsOn = value;
            updateReset?.Invoke();
            ApplyReactiveState(card, s);
        });
    }

    private void WireToggle(ToggleSwitch toggle, SettingDescriptor s)
    {
        if (s.ConfirmOnEnable is null)
        {
            toggle.Toggled += (_, _) =>
            {
                if (_syncingFromModel) return;
                Write(s, toggle.IsOn);
            };
            return;
        }

        bool confirmInFlight = false;
        toggle.Toggled += async (_, _) =>
        {
            if (_syncingFromModel) return;
            if (!toggle.IsOn)
            {
                Write(s, false);
                return;
            }
            if (confirmInFlight) return;

            confirmInFlight = true;
            try
            {
                if (await s.ConfirmOnEnable(_host.XamlRoot))
                {
                    Write(s, true);
                }
                else
                {
                    _syncingFromModel = true;
                    try { toggle.IsOn = false; }
                    finally { _syncingFromModel = false; }
                }
            }
            finally
            {
                confirmInFlight = false;
            }
        };
    }
}
