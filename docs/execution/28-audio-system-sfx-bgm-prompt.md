# Prompt #28 — Audio system: SFX + BGM + ambience, audio settings (ADR-057)

## Findings & Evidence
- Verified: the game has NO audio. No audio package (only `Silk.NET.Windowing`/`Silk.NET.Input` in `graphics/Carbon.Graphics.Windowing/Carbon.Graphics.Windowing.csproj:7-8`), no `.wav/.ogg/.mp3` in `resources/`.
- Verified: cues exist but go nowhere — `ForgeEnhancementVfx.SfxCue` (`desktop/Carbon.Desktop.Rendering/Effects/ForgeEnhancementVfx.cs:62,84`, `ForgeSfxCue.cs`) is only printed: `WorldGameplayScene.cs:547` `Console.WriteLine($"[ForgeSfx] {cue}")`.
- Verified: `SettingsPage` doc says "Display, audio, and accessibility" (`desktop/Carbon.Desktop.Rendering/Hud/SettingsPage.cs:13`) but has no audio options.
- Third-party asset precedent: free packs with attribution in `resources/vfx/ATTRIBUTION.txt` and `resources/thirdparty/`.
- Owner: full audio — SFX, BGM, settings for volume, music on/off, etc.

> Scope: new `graphics/Carbon.Graphics.Audio/` (or `desktop/Carbon.Desktop.Audio/` — pick per layer rules; never referenced by server), `desktop/` (cue wiring, settings UI), `resources/audio/` (+ ATTRIBUTION), `docs/adr/ADR-057-audio.md`, `docs/audio.md`, `tests/`.

=== PROMPT START ===

# ROLE
Client Audio Engineer + Sound Designer.

# GOAL
A complete, lightweight client audio system with mixed SFX/BGM/ambience, positional SFX, and full audio settings — server untouched.

# TASKS
1. **ADR-057 (Accepted)**: choose backend (prefer `Silk.NET.OpenAL` + OpenAL Soft runtime, matches Silk stack; OGG decode via a small permissively-licensed managed decoder e.g. NVorbis) — justify, AOT/trimming notes, Linux/Windows/macOS runtime packaging, WASM later.
2. **Engine**: buses Master / Music / SFX / Ambience / UI with linear-dB volume, mute; pooled voices (cap e.g. 32) with priority + distance culling; positional 2D panning/attenuation relative to the camera; per-cue random pitch/volume variation and cooldown to avoid spam; streaming BGM with crossfade; zero per-frame allocation; graceful no-audio fallback if device missing (log once, never crash).
3. **Cue catalog** `resources/audio/audio.json` (data-driven: cue id → files, bus, volume, pitch range, max instances, cooldown). Wire cues from existing events (client only):
   - Combat: player swing per weapon type, hit/crit, monster hurt/death, boss telegraph/roar/enrage, projectile launch/impact, skill casts (per element), player hurt/death, level up.
   - World: footsteps per biome surface (grass/sand/stone/snow/water/wood floors), jump/land, swim/splash, harvest (chop/mine/pick), loot pickup (item/gold/diamond), door, build place/break, campfire crackle.
   - Systems: forge (replace the `[ForgeSfx]` console line with real cues per `ForgeSfxCue`), smelting furnace loop, enchant roll/result, trade buy/sell, repair, eat/drink, portal/airship travel.
   - UI: click, hover, open/close modal, error/refuse (no text — sound replaces it), notification.
   - Ambience by biome + day/night + rain (birds, insects, wind, waves, lava, swamp), crossfaded with `Atmosphere`.
   - BGM: menu theme, Skyhaven town, overworld day/night sets per biome group, combat/boss music that fades in on boss engage and out after combat, death sting.
4. **Assets**: download free assets ONLY with licenses allowing free commercial use + bundling (CC0 preferred: e.g. Kenney, OpenGameArt CC0, Freesound CC0); record author/URL/license per file in `resources/audio/ATTRIBUTION.txt`; keep total size reasonable (OGG, mono for SFX, ~96–128 kbps music). If network blocks downloads, generate procedural SFX (sfxr-style) and placeholder loops, open an issue for real music.
5. **Settings** (Settings modal, short labels only, no explanatory sentences, persisted in UiSettings, applied live): Master volume, Music volume, SFX volume, Ambience volume, UI volume (sliders 0–100), Music on/off, Mute all, Mute when window unfocused (default on), Audio output device (if backend supports), Combat music on/off. Localize en/vi.
6. **Docs**: `docs/audio.md` (buses, cue table, how to add a sound, licensing rules).
7. **Tests**: catalog validation (every cue file exists, bus valid, license entry present); volume math (dB/linear, mute, bus × master); voice pool cap & priority eviction; cue cooldown; settings round-trip; no-device fallback doesn't throw; zero-alloc on per-frame mixer update (Release guard pattern).

# CONSTRAINTS
- Server/contracts/engine must NOT reference audio. Layer rules per AGENTS.md. Native AOT friendly.
- Concurrent PRs #26 (GL/minimize) and #27 (pixel settings in Settings modal) — merge origin/master on conflicts, no force-push.
- Follow `csharp-style`, `performance-aot`, `testing-style`, `review-gates`, `carbon-docs-style`. Zero warnings. Never ask; never use send_message/send_later; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] ADR-057 Accepted; audio project builds; game runs with and without an audio device.
- [ ] All cue groups above wired; BGM + ambience crossfade; forge console print replaced.
- [ ] Settings rows present, persisted, live.
- [ ] ATTRIBUTION complete; named tests pass; build/test Graphics + Desktop slnx (Release) → 0 warnings.
- [ ] Commit `[exec/28]`; draft PR `feature/audio-system` with cue table and license summary.

=== PROMPT END ===
