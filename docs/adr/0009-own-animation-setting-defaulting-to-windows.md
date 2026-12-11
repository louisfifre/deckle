---
description: Deckle's own animations follow one Deckle setting whose default is the Windows animation preference.
---

# ADR-0009 — Give Deckle its own animation setting, defaulting to Windows

## Why

The Windows "Animation effects" switch carries two wishes that Deckle cannot tell apart: some people turn it off because motion hurts them, others because the animations of Windows are slow. Followed to the letter, it took the HUD's only activity signal, the outline that turns while a take is processed, away from the second group; ignored, it would hurt the first.

## Statement

Every animation Deckle draws itself reads one setting, `Appearance.Animations`, through `Deckle.Hud.AnimationPreference`, and never reads the Windows preference directly. Same as Windows is the default; On animates whatever Windows says; Reduced animates nothing. The setting sits on the General page, because it acts on all of Deckle. A person whose Windows animations are off, and who never chose, is offered Deckle's animations once, by a notification at launch.

Under Reduced, nothing that turns is shown frozen: the processing states show only the stopped clock. Live measurements, such as the outline that answers the microphone and the pause countdown, still update, without the glide between samples. Animations that WinUI draws itself keep following Windows.

## Rejected alternatives

- Following Windows only: a person who turned the Windows animations off for speed loses Deckle's activity signal with them.
- Always running the processing rotation: it forces a turning motion on the people the Windows switch protects.
