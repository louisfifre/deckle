using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Anytype;
using Deckle.Notifications;

namespace Deckle.App;

public static class AnytypeNotifications
{
    public const string BinAction = "bin";
    public const string KeepAction = "keep";

    public static readonly NotificationDescriptor DeleteApproval = new(
        Id: "anytype.delete_approval",
        Category: "anytype",
        TitleKey: "AnytypeNotifications_DeleteApproval_Title",
        BodyKey: "AnytypeNotifications_DeleteApproval_Body",
        Severity: NotificationSeverity.Warning,
        Channel: NotificationChannel.Toast,
        Actions: new[]
        {
            new NotificationAction(BinAction, "AnytypeNotifications_DeleteApproval_Bin"),
            new NotificationAction(KeepAction, "AnytypeNotifications_DeleteApproval_Keep"),
        });

    public static readonly NotificationDescriptor DeleteApprovalLinked = new(
        Id: "anytype.delete_approval_linked",
        Category: "anytype",
        TitleKey: "AnytypeNotifications_DeleteApproval_Title",
        BodyKey: "AnytypeNotifications_DeleteApprovalLinked_Body",
        Severity: NotificationSeverity.Warning,
        Channel: NotificationChannel.Toast,
        Actions: DeleteApproval.Actions);

    public static IReadOnlyList<NotificationDescriptor> All { get; } = new[] { DeleteApproval, DeleteApprovalLinked };
}

public sealed class ToastDeletionApproval : IDeletionApproval
{
    public async Task<DeletionApprovalOutcome> RequestAsync(DeletionCandidate candidate, CancellationToken ct)
    {
        bool linked = candidate.LinkCount > 0;
        NotificationDescriptor descriptor = linked
            ? AnytypeNotifications.DeleteApprovalLinked
            : AnytypeNotifications.DeleteApproval;

        if (NotificationDispatcher.Instance is not { } dispatcher
            || !dispatcher.CanPrompt(descriptor))
            return DeletionApprovalOutcome.Unavailable;

        object?[] bodyArgs = linked
            ? new object?[] { candidate.Name, candidate.TypeKey, candidate.LinkCount }
            : new object?[] { candidate.Name, candidate.TypeKey };

        NotificationResponse? response = await dispatcher.PromptAsync(descriptor, bodyArgs, ct)
            .ConfigureAwait(false);

        return response?.ActionId switch
        {
            AnytypeNotifications.BinAction => DeletionApprovalOutcome.Approved,
            AnytypeNotifications.KeepAction => DeletionApprovalOutcome.Declined,
            _ => DeletionApprovalOutcome.Unanswered,
        };
    }
}
