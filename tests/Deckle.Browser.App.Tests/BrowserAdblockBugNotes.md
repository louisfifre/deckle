# Browser ad blocker bug notes

## A page's document waited 500 ms for a cosmetic script that waited for the document

- **Trigger:** any top-level navigation to a site whose cosmetic answer gives a script, which is nearly every site: the 463 generic hide selectors without a class or an id apply everywhere unless the site has a generichide exception (Wikipedia and GitHub had none to apply).
- **Observed symptom:** the maintainer found browsing slow. On 29 November 2026, with the real lists, the page's first byte (Navigation Timing's responseStart) came at about 550 ms on lemonde.fr, lefigaro.fr and marmiton.org with the blocker, against about 60 ms without it; the first paint moved by about 400 ms on average over the measured pages, cold and warm. Every such load logged `CosmeticScriptLate` with `wait_ms` near 503. The local race walk's 20 loads each waited 500 ms too.
- **Cause:** `OnWebResourceRequested` held the document's request (a deferral) until the task of `AddScriptToExecuteOnDocumentCreatedAsync` for that navigation completed, at most 500 ms. That add completes only once the navigation's response begins: measured without the hold, it completed 5 to 10 ms after the first byte; with the hold, 5 to 10 ms after the hold ran out. The hold therefore always ran to its limit. Observed in the timings; why WebView2 orders the add behind the navigation is inferred, not documented.
- **Violated invariant:** the shell never makes a page's own request wait for work that the same navigation must progress to finish. The comment at the head of `BrowserWindow.Adblock.cs` says why the document is not held.
- **Recurrence cue:** a deferral taken in `WebResourceRequested` that awaits a WebView2 call on the same view (a script add, an `ExecuteScriptAsync`, a DevTools call), or any time limit that every page reaches.

Guarded by the check "a page's document is never held for its cosmetic script" in `CosmeticRaceWalk` (src/Deckle.Browser.App), which fails when a load's first byte on the loopback server comes 250 ms or more after its start (11 ms without the hold, 500 ms or more with it). It is a self-check walk, not a test of this suite: the hold lives in the window's request handler, which no seam reaches outside a running web view.

Uncertain: whether the cosmetic script runs before a real site's first script. With and without the hold, the walk's constructed hide sheet was found at the end of about half the cold loads and of no warm load, on lemonde, lefigaro and marmiton alike; the local race walk holds 20 of 20 both ways.
