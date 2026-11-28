# Browser observability bug notes

## A listener's list was read while another test wrote to it

- **Trigger:** the merge gate ran the whole C# suite, with test classes in parallel, while `UboReleaseCheckedEventTests` asserted on the events its own `EventListener` had captured from `DeckleBrowserViewsSource`.
- **Observed symptom:** `InvalidOperationException: Collection was modified; enumeration operation may not execute` in `TheCheckCarriesTheTagAndTheOutcomeOnly`, once, in the gate of 28 November 2026; the test passed alone. `CosmeticScriptLateEventTests` had the same shape and did not fail that run.
- **Cause:** the listener added events under a lock, but `Assert.Single` enumerated the `List` without it. The provider is one per process, so events written by other tests running at the same time reach every enabled listener and can arrive during the enumeration. Inferred from the stack and the code; the concurrent writer was not identified.
- **Violated invariant:** a test reads a listener's captured events only from a copy taken under the listener's lock (as `Deckle.TestSupport.TestEventListener.Events` does).
- **Recurrence cue:** a test's own `EventListener` subclass exposing its `List<EventWrittenEventArgs>` directly to `Assert.*` or LINQ.

Guarded by the copy in `UboReleaseCheckedEventTests.Capture.Snapshot` and `CosmeticScriptLateEventTests.Capture.Snapshot`. No regression test reproduces the race: it needs another writer at the same instant, which a test cannot cause through a seam the design has.
