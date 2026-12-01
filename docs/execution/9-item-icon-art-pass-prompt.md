# Prompt #9 — Item icon art pass: richer silhouettes, highlights and tier backdrop

## Findings & Evidence
- Verified: item art is very sparse — e.g. `copper_ingot` 2 shapes, `coal` 2, `ember_shard` 2, `demon_horn` 2, `iron_axe` 3, `bread` 3, `copper_sword` 4, `arcane_staff` 4 (`resources/art/items/*.cvg.json`, 95 files). `items_showcase.png` shows tiny flat glyphs that fill ~40% of their slot.
- Verified: each item already has `tier` and `accentColor` (`resources/art/items/copper_sword.cvg.json`), but slots only draw enhancement decor (`desktop/Carbon.Desktop.Rendering/Hud/Inventory/HotbarWidget.cs:154-162`, `EnhancementSlotDecor`), not tier/rarity.
- Verified: polygons must be convex, 3–12 vertices (`resources/art/README.md`, "Quy ước & Kiểm tra" §1) and are validated by desktop tests.

> Scope: `resources/art/items/`, `desktop/Carbon.Desktop.Rendering/Hud/Inventory/`, `tests/desktop/`.

=== PROMPT START ===

# ROLE
Technical Artist (declarative vector art) + Client UI Engineer.

# GOAL
Make every item icon readable and attractive at slot size: ≥ 6 shapes for weapons/tools/armour (≥ 4 for materials/food), a consistent light-from-top-left style (one highlight shape, one shadow/darker underside shape per main part), slot fill ≥ 65%, plus a subtle tier-coloured radial backdrop in inventory/hotbar slots.

# TASKS
1. Style rules (write them as a short section in `resources/art/README.md`): palette per material (wood, iron, copper, crystal, demon, bone, leather, cloth), 1.0 outline `#0F172A`, highlight = base lightened 25% placed top-left, shadow = base darkened 25% bottom-right, metal blades get a 0.7 white edge line, gems get a small white specular dot.
2. Rework ALL items with fewer than 5 shapes (list them via a script in the PR body) to meet the GOAL counts. Keep `itemId`, `id`, `gripX/gripY`, `restAngleDeg`, `worldScale`, `heldVisible` unchanged so held-weapon alignment does not break. Keep all polygons convex 3–12 vertices.
3. Scale shapes so the icon's bounding box fills ≥ 65% of the icon design box (compute bbox in a test helper).
4. Tier backdrop: in the slot render path (hotbar + inventory grid), before the icon draw `FillRadialGradient(center, slotSize*0.48, accent α 70, accent α 0)` using the item's `accentColor`, only when `tier ≥ 2`. Do not stack with enhancement decor intensity (draw backdrop first).
5. Regenerate `docs/screenshots/items_showcase.png` with existing capture tooling if possible; else open an issue.
6. Tests `tests/desktop/.../ItemArtQualityTests.cs`:
   - `AllItems_WeaponsToolsArmour_HaveAtLeastSixShapes`
   - `AllItems_Materials_HaveAtLeastFourShapes`
   - `AllItems_IconBoundingBox_FillsAtLeast65Percent`
   - `AllItems_GripAndScale_UnchangedFromBaseline` (baseline snapshot of grip/rest/scale captured from master in the test data)

# CONSTRAINTS
- No changes to item ids, stats, catalog mappings, server, contracts.
- If prompt #8 (cel-shading) is merged on master, don't duplicate its automatic shading with manual gradients; manual highlight shapes are still wanted.
- Follow `carbon-docs-style`, `csharp-style`, `testing-style`, `review-gates`. Zero warnings. Never ask; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] 4 named tests pass; existing art validation tests pass.
- [ ] README style section added.
- [ ] `dotnet build`/`dotnet test tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings, no new failures.
- [ ] Commit `[exec/9]`; draft PR to `master` with list of reworked items and showcase (or issue link).

=== PROMPT END ===
