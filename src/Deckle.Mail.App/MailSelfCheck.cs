using Deckle.Contributions;
using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Mail.Hub;
using Deckle.Vision;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Mail.App;

internal sealed class MailWalkContext(
    ContributionHost host,
    SelfCheckReport report,
    InterfaceCaptureRun run,
    string outputFolder,
    string? targetView,
    Action<string> step) : IContributionWalkContext
{
    public ContributionHost Host { get; } = host;
    public SelfCheckReport Report { get; } = report;
    public InterfaceCaptureRun Run { get; } = run;
    public string OutputFolder { get; } = outputFolder;
    public string? TargetView { get; } = targetView;

    public void Step(string state) => step(state);

    public static MailWalkContext From(IContributionWalkContext context) =>
        (MailWalkContext)context;
}

internal static class MailSelfCheck
{
    public static async Task WalkAsync(MailWalkContext context)
    {
        SelfCheckReport report = context.Report;
        InterfaceCaptureRun run = context.Run;
        string outputFolder = context.OutputFolder;
        string captures = Path.Combine(outputFolder, "captures");
        void Step(string name) => context.Step(name);

        var mail = (MailWindow)context.Host.Ensure("mail");
        OffscreenWindow.ShowInactive(mail);
        await WaitUntilLoadedAsync(mail);
        string? onlyView = context.TargetView;
        if (onlyView == MailRestWalk.Slug)
        {
            Step("mail/rest");
            await MailRestWalk.RunAsync(context, mail);
            return;
        }
        if (onlyView is not null && !MailWindow.CaptureSlugs.Contains(onlyView))
            report.Views = [.. MailWindow.CaptureSlugs];
        else await mail.WalkCapturesAsync(
            async visit =>
            {
                if (visit.KeepsPopup)
                {
                    report.Surfaces.Add(await CaptureWindowFrameAsync(
                        run, mail, "mail", visit.Slug, visit.Label, visit.Loaded, visit.LoadMs));
                    Step($"mail/{visit.Slug} done");
                    return;
                }
                (int closed, int left) = await CloseTransientPopupsAsync(mail);
                SelfCheckSurface surface = new("mail", visit.Slug, visit.Label, visit.Loaded, visit.LoadMs, null,
                    closed, left, "page-render");
                if (visit.Loaded && mail.CurrentPage is { } page)
                {
                    try
                    {
                        ElementImage.Result image = await ElementImage.CapturePageAsync(
                            page, Path.Combine(captures, $"mail-{visit.Slug}"));
                        string[] files = [.. image.Files.Select(f => Path.GetRelativePath(outputFolder, f))];
                        surface = surface with
                        {
                            Png = files[0],
                            Parts = files.Length > 1 ? files : null,
                            Width = image.Width,
                            Height = image.Height,
                        };
                    }
                    catch (Exception ex)
                    {
                        surface = surface with { Error = $"{ExceptionTypeName.Of(ex)}: {ex.Message}" };
                    }
                }
                report.Surfaces.Add(surface);
                if (visit.WholeWindow)
                    report.Surfaces.Add(await CaptureWindowFrameAsync(
                        run, mail, "mail", $"{visit.Slug}-window", visit.Label, visit.Loaded, visit.LoadMs));
                Step($"mail/{visit.Slug} done");
            },
            starting: (slug, label) => Step($"mail/{slug} ({label})"),
            only: onlyView);
    }
}
