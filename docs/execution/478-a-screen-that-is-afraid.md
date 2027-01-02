# Prompt 478: a screen that is afraid

Depends on prompt 459 (`feat/459-the-way-further-down`), on which this branch begins, and on the type `Dread` of prompt 477 (`feat/477-the-dark-that-listens`): merge that branch once the type is pushed, and until then work on the parts that do not need it. The pull request opens after 477 is in `master`.

## Goal

Under the ground the interface itself feels uneasy. It is the same interface, in the same place and as readable, but the player senses that something is wrong with it.

## Findings

- `docs/art/look.md` and `docs/art/hud-ui.md` rule every screen: one plate (`HudPlate`), `UiWindowFrame`, `UiPalette`, no ornament, light in square cells. The owner has rejected a screen that left this style ("does not fit at all").
- The edge of the screen belongs to `DamageVignetteWidget` and `LowHealthBeat`; top banners to `TopBanner` and `TopCards`; the death screen to `DeathScreenWidget`, `DeathVeil` and `DeathMotion`.
- `ExploredChunks`, `MinimapIconCollector` and the world map under `Minimap/WorldMap` draw what was discovered below.
- `ReduceMotion` and `ReduceFlashes` are in `DisplaySettings`.

## Decisions already made

- **One mood, in one place.** A value (`UnderworldMood` or a better name) made from the world and `Dread` holds the few colours and strengths that change; the plates, frames and bars read it. No widget asks by itself whether the hero is below, and no second palette grows beside `UiPalette`. Coming down it sets in over some seconds, at an ascent it lets go.
- **The plates**: glass a little colder and darker, the ember line burns low and uneven like a coal, the hairline breaks at a few places. Text keeps its colour and contrast.
- **The edge of the screen**: a dark that breathes very slowly, in cells, deeper with dread. It never covers bars, map, chat or an actor, and gives way to the low-health edge.
- **Arrival**: no cheerful banner. The name of the region comes up out of the dark, letter after letter out of order, stands, and goes out like a flame. Under it one short line that unsettles, a few for each region, in both languages, by the style of the existing texts.
- **Map and compass**: the unexplored is not empty but dark that stirs at its border; at high dread the border creeps in by a cell and back. Marks stay right, the way home is always shown truly.
- **The clock** shows no hour below, as no sun is there: a dark dial whose hand trembles.
- **Hearts**: with high dread and no fight the portrait looks aside for a moment.
- **Death below**: the veil closes from the edges, the light of the hero goes out last, its words are of its own.
- **Never lie about what matters**: life, mana, food, cooldowns, items, targets, numbers and buttons are always right, always still and always readable. No false messages in the chat, no false damage, no moved button.
- `ReduceMotion`: no breathing, creeping or trembling. `ReduceFlashes`: the ember line burns evenly.

## Tasks

1. The mood value and its use by the plates and frames.
2. Edge, arrival, map, clock, portrait, death.
3. Still pictures first: the whole screen in each region at low and high dread, the arrival, the map, the inventory and the death screen, 1280 by 720, in Vietnamese. Compare each with the same screen on the surface: it must be recognisably the same interface. Improve twice, then push them and tell the coordinator; animate after the answer, and go on meanwhile with what does not depend on the look.
4. A section in `docs/art/hud-ui.md`.

## Tests

- The mood is neutral on the surface and in a mine, sets in and lets go within the stated time, and survives a journey and a reconnect.
- The contrast of each text colour on the changed plate is not lower than on the surface.
- Bars, slots, buttons and marks have the same places and values with and without the mood.
- Both reduce settings; low health wins over the dark edge; no allocation in a steady frame.
- Recordings of windows on the surface do not change.

## Declared paths

`app/Carbon.App.Ui/Skin/**`, `app/Carbon.App.Hud/{Banners,Common,Composition,Elements,Minimap,Status}/**`, `app/Carbon.App.Abstractions/**`, `app/Carbon.App/{Gameplay,Scenes,CaptureHooks}/**`, `resources/localization/**`, `tools/screenshots/**`, `docs/art/hud-ui.md`, `docs/screenshots/478-a-screen-that-is-afraid/**`, `docs/execution/478-a-screen-that-is-afraid.md`, `tests/**`.

## Out of scope

Sounds and what happens in the world: prompt 477. The main menu. Ordinary mines.

## Definition of done

- [ ] The tests above pass and fail with their change taken out.
- [ ] The pictures with their surface twins are in the pull request.
- [ ] `git grep` shows that only the mood value decides whether the hero is below.
- [ ] `CI OK` is green.
