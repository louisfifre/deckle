---
description: The Anytype MCP gateway serves stateless requests and declares, for every tool, what a client may do when an outcome is unknown.
---

# ADR-0005 — Serve Anytype MCP stateless with explicit recovery contracts

## Why

A restart of the gateway must not break a client that comes back to the same URL, and clients differ in how they reconnect and retry. Some writes, such as a report, an object, a message or an upload, can commit before their answer is lost, and Anytype offers no general way to find out afterwards.

## Statement

The gateway uses the official C# MCP SDK's stateless Streamable HTTP transport on a fixed loopback URL. It authenticates each request by its bearer and builds that bearer's tools for the request. No tool relies on state kept between requests: a report id is returned and passed back explicitly, and a schema preview is a handle recomputed from the manifest the caller repeats.

Every tool declares whether it reads, changes or destroys, and whether an unknown outcome is safe to retry, must be checked, needs deduplication or stays uncertain; the gateway publishes this as MCP annotations, without branching on tool names. The REST client replays a `5xx` only where the exact effect is known to be safe to repeat, and a JSON-RPC id is never taken for a receipt.

## Rejected alternatives

- Keeping a transport that carries a session: recovery after a restart and the evolution of the protocol become Deckle's own work.
- Persisting sessions per bearer: ambiguous when clients share a bearer, and it turns transport state into domain state.
- Using the JSON-RPC id as an idempotency key: it is not durable and names no business operation.
