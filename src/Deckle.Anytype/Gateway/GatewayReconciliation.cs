namespace Deckle.Anytype;

internal enum GatewayAction
{
    Adopt,
    Replace,
    Spawn,
    Conflict,
}

internal sealed record GatewayDecision(GatewayAction Action, int ProcessId = 0, string Reason = "");

internal static class GatewayReconciliation
{
    public static GatewayDecision Decide(
        BackendListenerSnapshot listener,
        string? ownerPath,
        string expectedExecutable,
        string versionsRoot)
    {
        switch (listener.State)
        {
            case BackendListenerState.Unbound:
                return new(GatewayAction.Spawn);
            case BackendListenerState.Ambiguous:
                return new(GatewayAction.Conflict, Reason: "ambiguous_owner");
            case BackendListenerState.Failed:
                return new(GatewayAction.Conflict, Reason: "owner_unreadable");
        }

        if (ownerPath is null)
            return new(GatewayAction.Conflict, listener.ProcessId, "owner_unreadable");
        if (string.Equals(Path.GetFullPath(ownerPath), Path.GetFullPath(expectedExecutable), StringComparison.OrdinalIgnoreCase))
            return new(GatewayAction.Adopt, listener.ProcessId);
        if (GatewayPayload.IsStagedGateway(ownerPath, versionsRoot))
            return new(GatewayAction.Replace, listener.ProcessId);
        return new(GatewayAction.Conflict, listener.ProcessId, "foreign_owner");
    }
}
