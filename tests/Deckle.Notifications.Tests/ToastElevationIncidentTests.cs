using System.Linq;
using Deckle.Diagnostics;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Notifications.Tests;

[Collection(NotificationDispatcherCollection.Name)]
[Trait("Category", "observability")]
public sealed class ToastElevationIncidentTests
{
    [Fact]
    public void AnElevatedProcessIsAUserIncidentBesideTheWarning()
    {
        UserIncidentRegistry.Instance.Close(UserIncidents.ToastsElevated);
        using var listener = new TestEventListener("Deckle-Notifications");

        ToastChannel.ReportElevated();

        Assert.Single(listener.Events, e => e.EventId == DeckleNotificationsSource.EvtToastsUnavailable);
        UserIncident incident = Assert.Single(
            UserIncidentRegistry.Instance.Snapshot(), i => i.Id == UserIncidents.ToastsElevated);
        Assert.Equal("elevated", incident.Reason);
        UserIncidentRegistry.Instance.Close(UserIncidents.ToastsElevated);
    }
}
