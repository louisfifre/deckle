---
description: The Anytype MCP host runs in its own windowless gateway process, supervised by Deckle and kept running across Deckle's restarts and rebuilds.
---

# ADR-0008 — Run the Anytype MCP host in a supervised gateway process

## Why

Every MCP session, in every harness, keeps its Anytype access at all times, with no reconnection. A host inside Deckle's app closed its port at every relaunch and rebuild. Writes need no single point inside one process, because every mutating gesture already holds `SpaceWriteLock`, an operating-system file lock shared across processes. A process locks its own image and libraries, so a host run from the build output would make every rebuild fail.

## Statement

The MCP host, its client tokens and its client profiles run in `Deckle.Anytype.Gateway`, a windowless executable that Deckle.App does not reference. Deckle runs it only from a copy staged in a folder named by the fingerprint of its files, and the libraries leave the commit id out of their informational version, so that only a change of code restarts the gateway.

At start, Deckle adopts a gateway of its own build on the port, asks a gateway of another build to drain and exit, and touches no port another program holds. It restarts an exited gateway and never stops it on shutdown. The app answers the gateway's delete approvals over a named pipe restricted to the current user; with no app listening, a delete fails closed.

## Rejected alternatives

- Keeping the host in Deckle: every relaunch and rebuild cuts every session.
- A stdio relay per client: it hides a short gap, but the host still goes down, and each session locks an executable of its own.
- Running the gateway from the build output: a running gateway locks the libraries a rebuild overwrites.
