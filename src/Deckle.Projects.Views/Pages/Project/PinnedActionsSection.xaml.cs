using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal enum PinnedMenuKind
{
    Listed,

    NoMenu,

    NoShell,

    Unreadable,
}

internal sealed record PinnedSectionModel(
    PinnedMenuKind Menu,
    string? ErrorLines,
    IReadOnlyList<PinnedCardModel> Cards);

internal sealed partial class PinnedActionsSection : UserControl
{
    private readonly Dictionary<ActionRef, PinnedActionCard> _cards = [];
    private List<ActionRef> _order = [];

    public PinnedActionsSection()
    {
        InitializeComponent();
        TitleText.Text = ProjectsText.Get("Pinned_Title");
        PinIcon.Glyph = ProjectsGlyphs.Add;
        PinLabel.Text = ProjectsText.Get("Pinned_Pin");
        NoteText.Text = ProjectsText.Get("Pinned_Note");
        NoShellText.Text = ProjectsText.Get("Pinned_NoShell");
    }

    public event Action<ActionRef>? RunRequested;

    public event Action<ActionRef>? ShowTerminalRequested;

    public event Action? PinRequested;

    public Button PinButton => PinActionButton;

    public NoScriptMenuNotice NoMenu => NoMenuNotice;

    public ScriptMenuErrorNotice ErrorNotice => MenuErrorNotice;

    public IReadOnlyList<PinnedActionCard> CardsForReview => [.. _order.Select(a => _cards[a])];

    public bool NoteIsShown => NoteText.Visibility == Visibility.Visible;

    public void Apply(PinnedSectionModel model)
    {
        PinnedMenuKind kind = model.Menu;

        NoMenuNotice.Visibility = kind == PinnedMenuKind.NoMenu ? Visibility.Visible : Visibility.Collapsed;
        NoShellText.Visibility = kind == PinnedMenuKind.NoShell ? Visibility.Visible : Visibility.Collapsed;
        MenuErrorNotice.Visibility = kind == PinnedMenuKind.Unreadable ? Visibility.Visible : Visibility.Collapsed;
        if (kind == PinnedMenuKind.Unreadable) MenuErrorNotice.Show(model.ErrorLines ?? "");

        PinActionButton.Visibility = kind == PinnedMenuKind.Listed ? Visibility.Visible : Visibility.Collapsed;

        bool showCards = kind is PinnedMenuKind.Listed or PinnedMenuKind.Unreadable;
        IReadOnlyList<PinnedCardModel> cards = showCards ? model.Cards : [];
        SetCards(cards);
        Cards.Visibility = cards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        NoteText.Visibility = kind == PinnedMenuKind.Listed ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetCards(IReadOnlyList<PinnedCardModel> models)
    {
        List<ActionRef> order = [.. models.Select(m => m.Action)];
        if (!order.SequenceEqual(_order))
        {
            var elements = new List<UIElement>();
            _cards.Clear();
            foreach (ActionRef action in order)
            {
                var card = new PinnedActionCard(action);
                card.RunRequested += a => RunRequested?.Invoke(a);
                card.ShowTerminalRequested += a => ShowTerminalRequested?.Invoke(a);
                _cards[action] = card;
                elements.Add(card);
            }

            _order = order;
            Cards.ItemsSource = elements;
        }

        foreach (PinnedCardModel model in models) _cards[model.Action].Apply(model);
    }

    private void OnPinClick(object sender, RoutedEventArgs e) => PinRequested?.Invoke();
}
