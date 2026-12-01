# Prompt #10 — Monster and hero rig detail pass (faces, materials, silhouettes)

## Findings & Evidence
- Verified (`docs/screenshots/monsters_showcase.png`, `hero_bodies.png`): monster and hero rigs are small, flat-colour blocks; faces are 2–3 dots; materials (fur, stone, cloth, metal) look identical.
- Verified shape counts (`resources/art/monsters/*.cvg.json`): `death_knight` 22, `drift_jelly` 20, `glacial_titan` 24, `piranha_slime` 24, `slime_king`/`wild_slime` 25 (24 ellipses + 1 polygon); hero `resources/art/characters/base_hero.cvg.json` 36 shapes, `human_female.cvg.json` 40.
- Verified: rigs are bone-based with keyframes (`idle`, `walk`, `attack*`; hero has 20 clips). Any new shape must attach to an existing `bone` so all animations keep working.
- Verified: polygon rule convex, 3–12 vertices (`resources/art/README.md`).

> Scope: `resources/art/monsters/`, `resources/art/characters/`, `tests/desktop/`. Data-only art pass.

=== PROMPT START ===

# ROLE
Technical Artist (declarative vector rigs).

# GOAL
Raise visual quality of all 17 monster rigs and the 2 hero body rigs through additive detail shapes, without changing bones, clips, sizes or gameplay hitboxes.

# TASKS
1. Per monster, add 6–14 detail shapes, attached to existing bones:
   - Faces: eye whites + pupils + 1 specular dot; brows/mouth line for humanoids; glowing eyes (bright core + darker ring) for wraith/demon/death knight/golem.
   - Material cues: fur tufts (wolf), stone cracks + moss (golem), slime inner bubbles + top specular (slimes, jelly), bone segment lines (skeleton), armour plate edges + rivets (death knight, orc warlord), cloth folds (wraith, shaman), scales/fins (eel, leviathan, piranha), shell ridges (crab), ice facets (titan).
   - A darker underside/shadow shape on the torso for volume.
2. Hero (`base_hero`, `human_female`): add hair highlight strand, eye specular, nose/mouth hint at side/south facings, belt buckle, boot cuffs, shirt fold lines. Respect `facing` filters so north view stays clean. Do not break modular equipment overlays (`supportsModularHuman`).
3. Do NOT change `bones`, keyframes, `designHeight`/`worldHeight`, or any existing shape's position — only add shapes (re-ordering for z is allowed). Keep outline colour `#0F172A`.
4. Regenerate `docs/screenshots/monsters_showcase.png`, `hero_bodies.png`, `monsters_attack_phases.png` via existing capture tooling (`desktop/Carbon.Desktop/Capture/`) if headless capture works; else open an issue.
5. Tests `tests/desktop/.../RigDetailTests.cs`:
   - `AllMonsterRigs_HaveAtLeast30Shapes`
   - `HeroRigs_HaveAtLeast48Shapes`
   - `AllRigs_BonesAndClipsUnchangedFromBaseline` (baseline bone names + clip names captured from master)
   - existing `BodyRigParityTests` / art validation must still pass.

# CONSTRAINTS
- Data only: `resources/art/monsters/`, `resources/art/characters/`, plus tests and screenshots. No C# renderer changes.
- If prompt #8 (cel-shading) is on master, set `shade: 0` on eye/specular shapes you add.
- Polygons convex, 3–12 vertices. Follow `testing-style`, `review-gates`. Zero warnings. Never ask; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] 3 new named tests pass; existing art/rig tests pass.
- [ ] `dotnet build`/`dotnet test tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings, no new failures.
- [ ] Commit `[exec/10]`; draft PR to `master` with before/after shape counts table and screenshots (or issue link).

=== PROMPT END ===
