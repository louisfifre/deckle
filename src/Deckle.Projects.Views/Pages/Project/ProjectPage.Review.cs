using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed partial class ProjectPage
{
    public Task SettledForReview => _initialLoad;

    public bool IsRenamingForReview => NameEditor.IsEditing;

    public TextBox? RenameBoxForReview => NameEditor.Box;

    public void BeginRenameForReview() => NameEditor.BeginEdit();

    public bool OpenVersionsForReview()
    {
        if (!Readouts.InfoIsShown) return false;
        Readouts.OpenVersions(constrainToWindow: true);
        return true;
    }

    public void CloseVersionsForReview() => Readouts.CloseVersions();

    public bool VersionsFlyoutIsOpenForReview => Readouts.FlyoutIsOpen;

    public bool CopyInstallCommandForReview()
    {
        if (Pinned.NoMenu.Visibility != Visibility.Visible) return false;
        Pinned.NoMenu.Copy();
        return true;
    }

    public IReadOnlyList<string> OutlineForReview
    {
        get
        {
            List<string> lines = [];
            void Add(string label, string? value)
            {
                if (!string.IsNullOrEmpty(value)) lines.Add($"{label}: {value}");
            }

            Add("name", NameEditor.Text);
            Add("path", PathText.Text);
            if (BreadcrumbHost.Content is Breadcrumb crumb)
                Add("breadcrumb", Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(crumb));
            if (ScriptMenuButton.Visibility == Visibility.Visible) Add("button", ScriptMenuLabel.Text);
            if (MainButton.Visibility == Visibility.Visible)
                Add("accent", MainLabel.Text + (MainButton.IsEnabled ? "" : " (off)"));
            if (ShowTerminalButton.Visibility == Visibility.Visible) Add("button", ShowTerminalLabel.Text);
            if (MainLine.Visibility == Visibility.Visible) Add("main line", $"{MainLine.Kind}: {MainLine.Text}");
            if (MissingText.Visibility == Visibility.Visible) Add("missing", MissingText.Text);

            if (Readouts.Visibility == Visibility.Visible)
            {
                Add("version", Readouts.VersionText + (Readouts.InfoIsShown ? " (i)" : ""));
                Add("uncommitted", Readouts.UncommittedText);
                Add("agent", Readouts.AgentText);
            }
            if (OpenIn.Visibility == Visibility.Visible)
                Add("open in", string.Join(", ", OpenIn.LabelsForReview));
            if (Pinned.Visibility == Visibility.Visible)
            {
                if (Pinned.PinButton.Visibility == Visibility.Visible) Add("pin", "Pin an action…");
                if (Pinned.NoMenu.Visibility == Visibility.Visible) Add("no menu", Pinned.NoMenu.LinkText);
                if (Pinned.ErrorNotice.Visibility == Visibility.Visible) Add("menu error", Pinned.ErrorNotice.Lines);
                foreach (PinnedActionCard card in Pinned.CardsForReview)
                    Add("card", $"{card.LabelText} | {card.StateKind}: {card.StateText} | {card.ButtonText}{(card.ButtonIsEnabled ? "" : " (off)")}");
                if (Pinned.NoteIsShown) Add("note", "shown");
            }
            return lines;
        }
    }
}
