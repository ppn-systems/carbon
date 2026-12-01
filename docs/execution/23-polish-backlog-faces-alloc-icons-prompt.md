# Prompt #23 — Polish backlog: hero eye speckle (#266), armour FX zero-alloc guard (#276), icon nits

## Findings & Evidence
- Issue #266: female hero idle-south eyes read as speckle at 1x — `ModularCharacterOverlays.DrawFaceAndHair` / `DrawEye` (`desktop/Carbon.Desktop.Rendering/VectorArt/Characters/ModularCharacterOverlays.cs`) stacks lash circle + white + iris + pupil + lash bar + white highlight in ~3×3 px.
- Issue #276: `GearEffects_PerFrameMath_AllocatesNothing` (`tests/desktop/Carbon.Desktop.Tests/GearEffectsTests.cs:158`) does not cover the worn-armour forge/aura path.
- Review nits from PR #265 (items): Wolf Pelt silhouette still reads as armour; skill-scroll icons nearly identical (only gem colour differs); showcase labels cramped; hotbar durability bar overlaps the icon.

> Scope: `desktop/Carbon.Desktop.Rendering/` (overlays, hotbar), `resources/art/items/`, `desktop/Carbon.Desktop/Capture/` (showcase layout), `tests/desktop/`, `docs/screenshots/`.

=== PROMPT START ===

# ROLE
Client Rendering / Technical Artist (polish).

# GOAL
Close #266 and #276 and the small icon nits with clean, crisp pixel-art results.

# TASKS
1. #266: at small scales draw each eye as max 3 elements (white, dark pupil, 1 specular pixel) + optional 1-row brow; pick detail by on-screen size; idle and walk frames must match. Re-render `hero_bodies.png`, zoom-check, close #266 in the PR body (`Closes #266`).
2. #276: extend the zero-alloc probe to the worn-armour path (4 slots, +0..+10, 0–4 lines). `Closes #276`.
3. Icons: redraw Wolf Pelt as a flat hide (fur edge, leg nubs, tail); give each skill scroll a distinct emblem shape per skill (not only gem colour); fix showcase label spacing; move/shrink the hotbar durability bar so it never overlaps the icon. Re-render showcases and look.
4. Tests: keep existing art tests green; add `HeroEye_SmallScale_DrawsAtMostThreeShapes` and `Hotbar_DurabilityBar_DoesNotOverlapIcon`.

# CONSTRAINTS
- Desktop/art only. Concurrent PR #21 touches remote armour FX — merge origin/master on conflicts, no force-push.
- Follow `csharp-style`, `performance-aot`, `testing-style`, `review-gates`. Zero warnings. Never ask; never use send_message/send_later.

# DEFINITION OF DONE (DOD)
- [ ] #266 and #276 closed by the PR; icon nits done with screenshots.
- [ ] Named tests pass; `dotnet build/test tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings.
- [ ] Commit `[exec/23]`; draft PR.

=== PROMPT END ===
