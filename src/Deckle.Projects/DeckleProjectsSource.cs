using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Projects;

// Event ids are public in the ETW manifest: never reuse one; two [Event] methods sharing an id silence the provider.
[EventSource(Name = "Deckle-Projects")]
public sealed partial class DeckleProjectsSource : DeckleEventSource
{
    public static readonly DeckleProjectsSource Log = new();

    private DeckleProjectsSource() { }
}
