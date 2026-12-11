---
description: Deckle runs Anytype's headless backend in the person's interactive session, supervised by the resident app, and lets it outlive every Deckle process.
---

# ADR-0002 — Supervise the Anytype headless backend from Deckle's resident app

## Why

The backend needs the interactive user's keyring and DPAPI context, and it must stay warm across Deckle's restarts, rebuilds and crashes, because every client that reaches Anytype goes through it.

## Statement

Deckle installs `anytype-cli` and supervises it from the resident app: the app starts `anytype-cli serve` without a window in the person's interactive session, or adopts the one already running, and watches its health while Deckle lives. Deckle never stops the backend when it exits; a rebuild or a crash ends the supervision, not the backend. Where the MCP host runs is ADR-0008.

## Rejected alternatives

- A Windows user service: it runs outside the interactive session and loses the keyring and DPAPI context.
- A scheduled task with no trigger: it runs as the person, but its console path brought a shutdown failure of its own.
- A child process stopped with Deckle: simple ownership, but every rebuild or crash would tear down the warm backend.
