using CommunityToolkit.WinUI.Controls;
using Deckle.Browser;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

public sealed partial class ShortcutsSettings : UserControl, ISettingsSection
{
    private readonly List<(string Group, string Action, IReadOnlyList<string> Chords)> _shown = [];

    public ShortcutsSettings()
    {
        InitializeComponent();
    }

    public string Title => Section.Title;

    void ISettingsSection.Bind(BrowserSettingsContext context)
    {
        Groups.Children.Clear();
        _shown.Clear();
        foreach ((ShortcutGroup group, IReadOnlyList<ShortcutRow> rows) in ShortcutGroups.Build())
        {
            string groupName = BrowserText.Get("ShortcutGroup_" + group);
            Groups.Children.Add(new TextBlock
            {
                Text = groupName,
                Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
                Margin = new Thickness(1, 12, 0, 0),
            });
            foreach (ShortcutRow row in rows)
            {
                string action = BrowserText.Get("Shortcut_" + row.Action);
                var card = new SettingsCard { Header = action, Content = Caps(row) };
                AutomationProperties.SetName(card, action);
                Groups.Children.Add(card);
                _shown.Add((groupName, action, [.. row.Chords.Select(c => string.Join("+", c))]));
            }
        }
    }

    private StackPanel Caps(ShortcutRow row)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        bool first = true;
        foreach (IReadOnlyList<string> chord in row.Chords)
        {
            if (!first)
            {
                line.Children.Add(new TextBlock
                {
                    Text = BrowserText.Get("ShortcutsSettings_Or"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                });
            }
            first = false;
            var keys = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            foreach (string key in chord)
            {
                keys.Children.Add(new Border
                {
                    Style = (Style)Resources["KeyCapStyle"],
                    Child = new TextBlock { Text = key, VerticalAlignment = VerticalAlignment.Center },
                });
            }
            line.Children.Add(keys);
        }
        return line;
    }

    internal IReadOnlyList<(string Group, string Action, IReadOnlyList<string> Chords)> ShownForReview => _shown;
}
