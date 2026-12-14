# HUD theme bug notes

## The HUD clock kept the old theme's colour after a light/dark switch

- **Trigger:** Windows switches light/dark while Deckle runs (reported by the maintainer on 14 Dec 2026 for the automatic switch). Reproduced by an agent in the self-check by forcing `RequestedTheme` Light, Dark, Light on the HUD's root, which raises the same `ActualThemeChanged` the system switch raises.
- **Observed symptom:** with the old code the digits of the HUD clock read `#C5FFFFFF` (white) in Light, Dark and Light again: white digits on the light Mica. With the fix they read `#9E000000` in Light and `#C5FFFFFF` in Dark.
- **Cause (observed):** `HudChrono.ApplyRestTone` read the tone with `Application.Current.Resources[key]`, a brush frozen to the application's theme. The `ActualThemeChanged` handler re-pushed the tone through the same lookup, so it re-pushed the old theme's colour. The same trap was fixed twice before (commits c569a6468 and 9b7915784).
- **Not established:** that the Windows switch itself reaches the HUD the same way; no agent changed the system theme. The Mica follows through `ActiveMicaBackdrop`, not checked.
- **Invariant:** a brush set in code on a themed surface comes from a `{ThemeResource}` declared in the surface's own resources, never from `Application.Current.Resources`.
- **Fix:** the three rest tones are `SolidColorBrush` resources of `HudChrono` with a `ThemeResource` colour, found through `ChronoRoot.Resources`; they follow the theme by themselves, so the re-push on theme change is gone.
- **Recurrence cue:** `Application.Current.Resources[...]` of a brush or colour in `src/Deckle.Hud`.
- **Regression coverage:** the HUD step of `scripts/self-check.ps1` (`App.SelfCheck.Hud.cs`) throws when the clock digit has the same colour in Light and in Dark. It forces the element theme; it does not perform the Windows switch.
