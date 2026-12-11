---
description: Deckle provisions each specialized Anytype space from a versioned plan that composes shared fragments, carries templates and views, and holds no live Anytype id.
---

# ADR-0010 — Provision Anytype spaces from versioned plans

## Why

Deckle sets up several Anytype spaces whose domains and tools differ. One universal space would couple unrelated domains and widen the data each tool can reach; fully separate definitions would copy the shared concepts and let them drift. Anytype gives spaces and schema elements opaque ids in each installation, so a live id cannot be an authored key. An object copies its template's body once, at birth, so a space rebuilt without its templates lacks what shapes every object.

## Statement

A versioned plan per space is the source of truth for that space. Plans compose shared fragments, and a definition whose meaning belongs to one space stays in its plan; reuse is composition, never an inherited base plan. Properties and types keep stable English keys. A plan holds no Anytype id: the provisioner creates or finds the live elements at installation and records each key's id in the installation state.

A plan carries templates with their bodies and views, default templates, type views, collections, queries and pages, and the provisioner creates templates before any object. Display names are written inline, in one language; localized resources come back as a new decision the day one space must exist in two languages. What the bot's key cannot write, the sidebar and the views of native types, is a manual step named for the person. The setup provisioner stays apart from the interactive schema-admin surface.

## Rejected alternatives

- One universal space: unrelated domains, permissions and tools become coupled.
- One complete, independent definition per space: shared concepts are copied and drift apart.
- A base plan inherited by each space: local meaning depends on an implicit parent, and chains of overrides grow.
- Cloning a reference space or freezing its live ids: not portable across accounts and fresh installations, and mutable live state becomes the source.
- Templates and views left out of the plan: every rebuild needs a long manual pass, and objects are born without their template.
- Localized resources now: a second build of the format for a need nobody has yet.
