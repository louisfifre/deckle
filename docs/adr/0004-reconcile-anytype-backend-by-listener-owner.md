---
description: Deckle adopts or starts the Anytype backend only once it has proved which trusted process owns the REST listener, and keeps provider versions outside its own payload.
---

# ADR-0004 — Reconcile the Anytype backend by listener owner

## Why

The backend outlives the Deckle that started it (ADR-0002), so an outgoing Deckle and its successor can overlap while the backend warms up. A healthy answer on the fixed port proves that something serves, not that a trusted process does; a scan of process names proves a trusted image, not that it serves. A provider kept inside Deckle's replaceable payload also blocked updates while it ran, and was deleted with the old payload once stopped.

## Statement

Provider versions live as immutable folders in a per-user root outside Deckle's payload. A version is staged and checked whole, then one manifest, replaced atomically, makes it the next to launch; activating it never interrupts a healthy older one.

Every decision to adopt or start runs under one named, per-user, cross-session Windows mutex, held from the inspection to the readiness; an abandoned mutex means a full new inspection.

A process is accepted only when it is alive, its image belongs to the trusted provider set, the Windows TCP owner table gives it the listener, the health endpoint answers, and a second read of the table still gives it the listener. An unknown or unreadable owner blocks any start and shows an endpoint conflict. Before each credentialed request the owner is proved again, and a failed proof refuses the request before the bearer leaves the process.

## Rejected alternatives

- A health check plus a scan of executables: neither observation proves that the same process is the one that answers.
- A lock or lease file: it needs its own recovery of stale files, where a Windows mutex already brings abandonment and a per-user scope.
- Stopping and restarting the backend at every launch: it breaks the warm backend and turns every update into an interruption.
