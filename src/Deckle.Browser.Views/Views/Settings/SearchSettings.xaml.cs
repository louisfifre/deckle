using CommunityToolkit.WinUI.Controls;
using Deckle.Browser;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Browser.Views;

// ─── Settings: the search engines ────────────────────────────────────────────
//
// The list lives in SearchEngines (the domain); this draws it and writes it
// when a gesture ends. The default is a dropdown among the engines; an engine
// added has a card with its address and a Remove button; the form below adds
// one and says under the field why one is refused. Nothing a person types or
// searches enters the log: the gestures are names.
public sealed partial class SearchSettings : UserControl, ISettingsSection
{
    private BrowserSettingsContext? _context;
    private Button? _resetDefault;
    private bool _building;
    private readonly Dictionary<string, Button> _removeButtons = new(StringComparer.OrdinalIgnoreCase);

    public SearchSettings()
    {
        InitializeComponent();
        AddButton.IsEnabled = false;
    }

    public string Title => Section.Title;

    void ISettingsSection.Bind(BrowserSettingsContext context)
    {
        _context = context;
        _resetDefault = ResetWheel.Create(DefaultCard, BrowserText.Get("SearchSettings_ResetDefault"), ResetDefault);
        DefaultActions.Children.Add(_resetDefault);
        context.Engines.Changed += (_, _) => Rebuild();
        Rebuild();
    }

    // The dropdown and the cards follow the list.
    private void Rebuild()
    {
        if (_context is null) return;
        SearchEngines engines = _context.Engines;
        _building = true;
        DefaultBox.Items.Clear();
        foreach (SearchEngine engine in engines.All) DefaultBox.Items.Add(engine.Name);
        DefaultBox.SelectedItem = engines.Default.Name;
        _building = false;
        if (_resetDefault is not null) _resetDefault.IsEnabled = engines.DefaultDiffers;

        EngineCards.Children.Clear();
        _removeButtons.Clear();
        foreach (SearchEngine engine in engines.All)
        {
            var card = new SettingsCard { Header = engine.Name, Description = engine.Address };
            AutomationProperties.SetName(card, engine.Name);
            if (!engine.IsBuiltIn)
            {
                string remove = string.Format(System.Globalization.CultureInfo.CurrentCulture, BrowserText.Get("SearchSettings_Remove_Format"), engine.Name);
                var button = new Button { Content = BrowserText.Get("SearchSettings_Remove") };
                AutomationProperties.SetName(button, remove);
                string name = engine.Name;
                button.Click += (_, _) => Remove(name);
                card.Content = button;
                _removeButtons[engine.Name] = button;
            }
            EngineCards.Children.Add(card);
        }
    }

    private void OnDefaultChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_building || _context is null || DefaultBox.SelectedItem is not string name) return;
        using var gesture = new GestureScope(BrowserGesture.SearchEngineDefault);
        if (_context.Engines.SetDefault(name)) _context.SaveEngines();
    }

    private void ResetDefault()
    {
        if (_context is null) return;
        using var gesture = new GestureScope(BrowserGesture.SearchEngineDefault);
        _context.Engines.ResetDefault();
        _context.SaveEngines();
    }

    private void Remove(string name)
    {
        if (_context is null) return;
        using var gesture = new GestureScope(BrowserGesture.SearchEngineRemove);
        if (_context.Engines.Remove(name)) _context.SaveEngines();
    }

    // ── The form ─────────────────────────────────────────────────────────────

    // Typing clears what was said of the last try; Add waits for both fields.
    // What was refused stays said while the fields still hold what was refused: a TextChanged
    // that arrives late, from text set in code, must not wipe the message.
    private string? _refusedPair;

    private void OnAddTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_refusedPair != NameBox.Text + "|" + AddressBox.Text) AddError.Visibility = Visibility.Collapsed;
        UpdateAddEnabled();
    }

    private void UpdateAddEnabled() =>
        AddButton.IsEnabled = NameBox.Text.Trim().Length > 0 && AddressBox.Text.Trim().Length > 0;

    private void OnAddKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || !AddButton.IsEnabled) return;
        e.Handled = true;
        Add();
    }

    private void OnAddClick(object sender, RoutedEventArgs e) => Add();

    private SearchEngineProblem Add()
    {
        if (_context is null) return SearchEngineProblem.NameMissing;
        using var gesture = new GestureScope(BrowserGesture.SearchEngineAdd);
        SearchEngineProblem problem = _context.Engines.Add(NameBox.Text, AddressBox.Text);
        if (problem == SearchEngineProblem.None)
        {
            NameBox.Text = "";
            AddressBox.Text = "";
            _context.SaveEngines();
        }
        else
        {
            gesture.Outcome = "refused";
            _refusedPair = NameBox.Text + "|" + AddressBox.Text;
            AddError.Text = BrowserText.Get(problem switch
            {
                SearchEngineProblem.NameMissing => "SearchSettings_NameMissing",
                SearchEngineProblem.NameTaken => "SearchSettings_NameTaken",
                SearchEngineProblem.AddressWithoutWords => "SearchSettings_AddressWithoutWords",
                _ => "SearchSettings_AddressNotHttps",
            });
            AddError.Visibility = Visibility.Visible;
        }
        return problem;
    }

    // ── What the walk presses and reads ──────────────────────────────────────

    /// <summary>Types the name and the address into the form and presses Add through its own
    /// automation peer; what the form says of a refusal is <see cref="AddErrorForReview"/>.</summary>
    internal SearchEngineProblem AddForReview(string name, string address)
    {
        NameBox.Text = name;
        AddressBox.Text = address;
        UpdateAddEnabled(); // TextChanged arrives later than this synchronous press
        SearchEngines engines = _context!.Engines;
        int before = engines.All.Count;
        if (new ButtonAutomationPeer(AddButton).GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke && AddButton.IsEnabled)
            invoke.Invoke();
        return engines.All.Count > before ? SearchEngineProblem.None : engines.Check(name, address);
    }

    /// <summary>What is said under the form now, empty when nothing.</summary>
    internal string AddErrorForReview => AddError.Visibility == Visibility.Visible ? AddError.Text : "";

    /// <summary>Chooses the engine in the dropdown, as a choice in its list does. False when there is none by that name.</summary>
    internal bool ChooseDefaultForReview(string name)
    {
        if (!DefaultBox.Items.Contains(name)) return false;
        DefaultBox.SelectedItem = name;
        return true;
    }

    /// <summary>Presses the Remove button of an added engine through its own automation peer.</summary>
    internal bool RemoveForReview(string name)
    {
        if (!_removeButtons.TryGetValue(name, out Button? button)) return false;
        if (new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke) return false;
        invoke.Invoke();
        return true;
    }

    /// <summary>The names the cards and the dropdown show.</summary>
    internal (IReadOnlyList<string> Cards, IReadOnlyList<string> Choices, string? Selected) ShownForReview =>
        ([.. EngineCards.Children.OfType<SettingsCard>().Select(c => (string)c.Header)],
         [.. DefaultBox.Items.OfType<string>()],
         DefaultBox.SelectedItem as string);
}
