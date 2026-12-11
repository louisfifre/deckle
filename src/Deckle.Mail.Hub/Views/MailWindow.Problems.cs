using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Mail.Hub;

public sealed partial class MailWindow
{
    private void RefreshProblems()
    {
        IReadOnlyList<MailProblem> problems = Session.Problems;
        SetProblemsButtonPresent(problems.Count > 0);
        if (problems.Count == 0)
        {
            ProblemsFlyout.Hide();
            return;
        }

        ProblemsBadge.Value = problems.Count;
        string name = MailText.Format("Problems_Name_Format", problems.Count);
        AutomationProperties.SetName(ProblemsButton, name);
        ToolTipService.SetToolTip(ProblemsButton, name);

        ProblemsList.Children.Clear();
        for (int i = 0; i < problems.Count; i++)
        {
            MailProblem problem = problems[i];
            if (i > 0)
                ProblemsList.Children.Add(new MenuFlyoutSeparator());
            ProblemsList.Children.Add(new ProblemLineView(
                problem, Session,
                command: () => OpenProblem(problem),
                dismiss: problem.CanBeDismissed ? Session.DismissAnytypeNotice : null));
        }
    }

    private void OpenProblem(MailProblem problem)
    {
        ProblemsFlyout.Hide();
        Go(problem.MailboxId is { } id ? MailDestination.MailboxSettings(id) : MailDestination.Settings);
    }

    public void OpenProblems(bool constrainToWindow = false)
    {
        if (!ProblemsButton.IsHitTestVisible) return;
        // WinUI refuses the change once the flyout has opened: set it only when asked, before the first opening.
        if (constrainToWindow && !ProblemsFlyout.ShouldConstrainToRootBounds)
            TryConstrain(() => ProblemsFlyout.ShouldConstrainToRootBounds = true);
        ProblemsFlyout.ShowAt(ProblemsButton);
    }

    private void SetProblemsButtonPresent(bool present)
    {
        ProblemsButton.Opacity = present ? 1 : 0;
        ProblemsButton.IsHitTestVisible = present;
        ProblemsButton.IsTabStop = present;
        AutomationProperties.SetAccessibilityView(
            ProblemsButton, present ? Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Content : Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
    }
}
