using Deckle.Contributions;
using Deckle.Mail.Hub;
using Deckle.Modules;

namespace Deckle.Mail.App;

internal sealed class MailContribution : IContribution
{
    public string Id => "mail";

    public ModuleDescriptor? Descriptor => null;

    public IReadOnlyList<ContributedWindow> Windows { get; } =
    [
        new ContributedWindow
        {
            Name = "mail",
            Create = () => new MailWindow(),
            Show = window => ((MailWindow)window).ShowAndActivate(),
            SetRecordingState = (window, isRecording) => ((MailWindow)window).SetRecordingState(isRecording),
        },
    ];

    public IReadOnlyList<ContributedWalk> SelfCheckWalks { get; } =
    [
        new ContributedWalk
        {
            WindowName = "mail",
            ShowsViewsAtRun = true,
            Run = context => MailSelfCheck.WalkAsync(MailWalkContext.From(context)),
        },
    ];

    public void Compose(IContributionContext context)
    {
    }
}
