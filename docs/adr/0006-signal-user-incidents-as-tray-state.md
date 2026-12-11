---
description: A degraded state that a gesture of the person ends is shown on the tray icon and in its menu; a Windows notification only asks the person for an action.
---

# ADR-0006 — Signal user-fixable incidents as tray state

## Why

Deckle keeps running when a module degrades, and the person needs to know, while it lasts, that a gesture of theirs would restore it. Deckle's first use is dictation, and a surface that takes the focus breaks it. Windows also drops notifications when Deckle runs elevated, which is itself one of the states to show. A one-off error the person cannot act on is a developer's record, not a state of the app.

## Statement

A user incident is a degraded state of one module that a gesture of the person ends. The module declares it by an id in the registry of `Deckle.Diagnostics`, and opens and closes it beside the log lines it already writes; the registry writes no log line of its own. The app shows every open incident as a dot on the tray icon and as one line per module at the top of the left-click menu, and that line opens Settings on the module's page. A Windows notification is kept for the moments Deckle asks the person to act. One-off errors are read in the log only.

## Rejected alternatives

- A notification for each error: it takes the focus during dictation, says nothing while Deckle runs elevated, and reports what the person cannot fix.
- A state derived from the `Warning` and `Error` lines: the log does not know which degradation a gesture ends, nor when it ended.
