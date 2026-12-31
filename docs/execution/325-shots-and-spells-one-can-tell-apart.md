# 325 — Shots and spells one can tell apart

> **Type:** feat
> **Scope:** desktop, resources, tools
> **Depends on:** 318 (monsters with blows of their own)
> **ADR:** ADR-164 "What strikes shows its element and its side" (written here, Accepted by delegation of the owner); it amends ADR-036 D10
> **Declared paths:**
> - `desktop/Carbon.Desktop.Rendering/World/ProjectileRenderer.cs`, new files in a new folder `desktop/Carbon.Desktop.Rendering/World/Shots/`
> - `desktop/Carbon.Desktop.Rendering/Effects/**` (not `Forge/`, `Moments/`)
> - `desktop/Carbon.Desktop.Rendering/Feedback/{StatusEffectTints,MonsterEffectTints,DebrisParticleEmitter,ImpactPresenter}.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/{ActorStatusPainter,GroundMarkerRenderer}.cs`
> - `desktop/Carbon.Desktop.Rendering/Overlays/{NameplateLayout,WorldEntityOverlayRenderer,CatchPlateRenderer}.cs`, `desktop/Carbon.Desktop.Rendering/World/Passes/{ScreenPass,SpriteVfxPass}.cs`
> - `desktop/Carbon.Desktop.Abstractions/Events/WorldVfxEvent.cs`
> - `resources/config/monsters.json` (`projectileVisual` and `visualVfxId` only), `resources/config/skills.json` (`projectileVisual` only)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/Carbon.ScreenshotTool/Sheets/**` (one new sheet), `tools/screenshots/scenarios.txt`
> - `docs/art/combat-animation.md`, `docs/art/look.md`, `docs/gameplay/monsters.md`, `docs/adr/ADR-164-*.md`, `docs/adr/ADR-036*.md` (one dated line), `docs/screenshots/325-*/**`
> - Caller edits only: `GroundPass.cs`, `WorldSceneRenderer.cs`, `WorldEffectsPass.cs`, `WorldActorRenderer.cs`, `RemoteActorPresenter.cs`, `LocalActorPresenter.cs` (all in `desktop/Carbon.Desktop.Rendering/World/**`), `desktop/Carbon.Desktop.Rendering/Feedback/CombatFeedbackTracker.cs` (it alone takes the events of a hit and a heal), `desktop/Carbon.Desktop.Networking/{Replication/CombatHitSession,Session/MultiplayerSession}.cs`, `desktop/Carbon.Desktop.Audio/Playback/WorldSoundCues.cs`

## Context

The owner wants the fights more beautiful, and a player must read them at a glance: what comes, what it does, whose it is. Today:

- **Two pictures for every shot.** `ProjectileRenderer` knows one six-cell arrow and one 5x5 orb, and changes only their colour. Of the 22 monster attacks that shoot, eight use the purple hex orb of the shaman (number 6): the gnoll trapper, who is told to shoot bolts, the dune scorpion, the crypt spider and the pharaoh among them. The ice titan throws purple dark bolts (4). The roc, the djinn and the siren shoot the cyan crystal arrows of a hero's bow (3). The skill `venom_volley` flies as crystal arrows too.
- **No friend or foe.** Heroes and monsters share the numbers 3 and 6. The packet names no owner.
- **No end.** A shot is gone from one frame to the next. The sound already knows where: `ArrowVoice` remembers the last place of each shot and plays the impact there.
- **No rest for the eye.** The core of an orb pulses every 80 ms whatever Reduce Flashes says, and gives light with that setting and on Low too.
- **The colour of a zone belongs to the monster.** `MonsterEffectTints` takes the first status effect of the kind, so all zones of a monster have one colour. The cast burst is always purple and the slam burst always orange.
- **Sheets that say something else.** The frost spell of the death knight ends in a healing heart; the chant of the warlord drops the pink sword sign of a buff; a leap into sand splashes acid; the wind of the djinn is poison gas or a pillar of fire.
- **Arrows seen twice.** `VolleyPainter` fans three small arrows while the real ones fly.
- **Off the grid.** The chips of a strike and of a broken item are smooth rectangles of 1.4 to 3.4 units at fractional places; chips on the ground are whole art pixels.
- **Signs that jump.** The signs of a status on a body are there in one frame and gone in the next.
- **Dead members.** Nothing in the game sets `WorldVfxEvent.FollowEntityId` or `FollowLocalPlayer`. The badge row of `VfxBadges`, the follow loop of `SpriteVfxLayer` and the `heroBadge` rectangle, which five classes hand on to keep plates away from it, therefore never do anything.

Look at `cast_day`, `combat_sword`, `r4mon_desert`, `r4mon_savanna`, `r4mon_tundra`, `windup_savanna`, `windup_night` and the sheet of attack phases first, on the base. These are capture scenarios of `tools/screenshots/scenarios.txt`.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

The rules of `docs/art/look.md` hold: whole art pixels on the ground, shape before colour, anticipate, strike, settle; one focal point. On top of them stands one language for everything that strikes: **form** tells the kind (arrow, bolt, venom, orb, shard, wave), **colour** the element (plain, fire, frost, storm, venom, dark, arcane, earth, water, life), **size** the danger, **the edge** the side; and each hit has a beginning, a peak and an end.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

**D1. One palette of elements.** Each element has three values (rim, middle, core), written once. Shots, zones, bursts and the signs on a body all read them there; the copies in `ActorStatusPainter`, `StatusEffectTints` and the monster painters go. The status effects keep their hues, so the strip in the HUD does not change. Two elements next to each other in one fight must differ in lightness as well as in hue.

**D2. One table of shots.** A row has the number, form, element and size. Heroes have the numbers 1 to 9, because the cast packet carries one digit; monsters have 10 and up. The number travels already, so no packet changes.

| Number | Who | Form | Element | Size |
| :--- | :--- | :--- | :--- | :--- |
| 1 | wooden and bone bows | arrow | plain | normal |
| 2 | staffs | orb | arcane | normal |
| 3 | crystal and storm bows | arrow | storm | normal |
| 4 | `venom_volley` | arrow | venom | normal |
| 6 | shaman staff | orb | dark | normal |
| 10 | skeleton_archer | arrow, bone head | plain | normal |
| 11 | gnoll_trapper | bolt, short and thick, with a weight on a cord | plain | normal |
| 12 | dune_scorpion, crypt_spider (poison) | venom, a drop with a tail of drops | venom | normal |
| 13 | crypt_spider (slimed) | venom, a ball of pale thread | plain | normal |
| 14 | orc_shaman, abyss_gazer | orb | dark | normal |
| 15 | ash_wraith | orb with licking flames | fire | normal |
| 16 | bloom_moth | orb, a loose ball of pollen | venom | small |
| 17 | storm_harpy | shard, a feather | storm | normal |
| 18 | dust_djinn | wave, a curl of sand | earth | normal |
| 19 | reef_siren | wave, a crest | water | normal |
| 20 | crimson_overlord | orb with licking flames | fire | heavy |
| 21 | glacial_titan | shard, a splinter of ice | frost | heavy |
| 22 | elder_rootwarden | bolt, a thorn | earth | heavy |
| 23 | tempest_roc | shard, a feather | storm | heavy |
| 24 | sun_scarab_pharaoh | venom | venom | heavy |

Number 5 goes. Heavy is about one and a half times normal, in whole art pixels. A number without a row (a mod) flies as 1 below 10 and as 11 from 10 up. Painted in one ink, the six forms are still told apart, each in all eight directions.

**D3. Friend or foe by the edge.** A hero's shot has the dark outline of today and a tail in one piece. A monster's shot has a red leading edge outside its outline and a broken tail. The rule reads the number (10 and up is a monster's), stands once, and the sign is seen in black as well as in colour. Another player's shot looks like your own, also in a duel; the client cannot know better.

**D4. A shot ends.** When a shot that was on the screen last frame is gone, it bursts at its last place, along its last way, for about 0.2 seconds in three steps: a hard peak, the parts apart, a few cells left. An arrow or bolt splinters, venom splashes and leaves drops, an orb breaks into a ring, a shard into pieces, a wave falls flat. The last places stand in a fixed memory of 64 shots, the oldest leaving first; entering another world or reconnecting empties it without a burst. The burst is a pure function of form, element, size and age. The beginning stays as 318 made it (`StrikeBurstRenderer`), in the colours of the element. Change nothing in the sound.

**D5. A zone has the colour of its attack.** The element comes from the sheet the attack names (`VisualVfxId` is in the phase packet); one function says which element a sheet has (38 is frost, 39 water). Without a sheet, or with a plain impact (2 to 7), the colour of the kind of attack stays. `SpellCast` and `Slam` of `MonsterAttackPainter` take the element's three values. `MonsterEffectTints` and `StatusEffectTints.ForTelegraph` go. Form, edge and timing of the zones stay as 318 left them.

**D6. The sheets say what the attack does.** In `monsters.json`:

- leaps of sand_wyrm, gnoll_raider, gnoll_warchief and sun_scarab_pharaoh: smoke or shockwave (31, 41) in place of the acid pool; tidecaller_hydra: bubbles (20)
- melee of gnoll_warchief, sun_scarab_pharaoh and tidecaller_hydra: an impact (2, 3) in place of the acid splash
- dust_djinn: smoke (31) for the cone and the circle; reef_siren and the water spells of tidecaller_hydra: the tidal dome (39)
- death_knight: ice (38); slime_king: the acid pool (35) in place of the heart; chants of orc_warlord and gnoll_warchief: the shockwave (41)
- glacial_titan: ice (38) for the shot, for the storm and in place of the tidal dome, which is water; the shot of sun_scarab_pharaoh: the acid splash (33); of elder_rootwarden: smoke (31)
- abyss_gazer and crypt_warden: the skull smoke (32) in place of poison

No other value of an attack changes, and the rule of 318 for heavy slams holds. A sheet also picks the sound; listen for none that no longer fits (`WorldSoundCues`).

**D7. The volley shows its release only.** `VolleyPainter` keeps the snap of the string and the puff, and its three arrows go; what flies is what the server sent.

**D8. Chips on the grid.** The chips of a strike and of a broken item lie on whole art pixels, as those on the ground do, and fade in steps, not smoothly. A monster's hit on the hero throws a small burst too, half of what the hero's own hit throws; today it only shakes the screen. Only a blow throws chips; a pulse of bleeding or burning throws none.

**D9. Signs come and go.** A sign on a body grows in over 0.1 seconds and leaves over 0.2, within the 30 quads a figure has today; a stun lasts half a second, so its sign is whole after the 0.1 seconds. A heal without a running heal skill (a potion) lets four leaves of `HealPainter` rise for 0.4 seconds. The breakthrough and its banner stay as they are.

**D10. Quiet settings.** With Reduce Flashes no pulse, no white peak and no light of a shot or burst. With Reduce Motion a shot holds one pose while it flies, and a burst is one still picture that fades. On Low no lights, half the tail and half the parts, but form, element and side are still told. `EffectLights.Allowed` stays the one rule for lights.

**D11. The dead goes.** Both follow members, the fields and loop behind them, `VfxBadges` (after D6 no attack shows a badge sheet), the `heroBadge` rectangle through all its callers, and the `StunnedStars` sheet of `CombatHitSession`: only a pulse of damage carries a status there, and a stun has none. `ActorStatusPainter` already draws the stars. Tests that hold only these go with them; name them in the pull request.

**D12. Budget.** A shot with its tail is at most 40 quads, a heavy one 60, a burst 40. 0 bytes per frame. No new draw call. `smoke_fight` stays within 20 draws, 103,000 vertices and 10 bytes, and `frame-budgets.json` is not raised.

## Tasks

1. Captures of today. Then the tests, red first where they name a fault:
   - the table: `Every_shipped_shot_has_a_row_and_every_row_a_shooter` (over `monsters.json`, `skills.json`, `items.json`), `No_monster_shoots_with_a_heros_number`, `The_trapper_shoots_a_bolt_and_the_scorpion_venom`
   - the picture: `Every_form_differs_in_one_ink` (all pairs), `A_monsters_shot_differs_from_a_heros_in_one_ink`, `A_heavy_shot_is_larger_than_a_normal_one`, `The_volley_shows_no_arrow_that_does_not_fly`
   - the end: `A_shot_that_is_gone_bursts_where_it_was_last_seen`, `A_new_world_forgets_the_shots`, `A_shot_off_the_screen_does_not_burst`
   - the zones: `A_zone_has_the_colour_of_its_attack` (two attacks of one monster), `An_attack_that_burns_freezes_or_poisons_has_a_sheet_that_does` (every shipped attack with a sheet)
   - the body: `A_chip_of_a_strike_lies_on_whole_art_pixels`, `A_hit_on_the_hero_throws_chips`, `A_sign_on_a_body_grows_in_and_leaves`, `A_potion_lets_leaves_rise`
   - the limits: `Quiet_settings_take_the_pulse_and_the_light_from_a_shot`, `Shots_and_bursts_stay_in_their_quads`, `Shots_and_bursts_allocate_nothing_in_a_frame`
2. The decisions, one per commit, each with the old code deleted in it; take captures often, look at them at full size, and go on until they are beautiful, not only correct.
3. One new sheet in the screenshot tool: every row of D2 in flight in eight directions, and its burst at four ages, in colour and in one ink, on grass, sand and snow. Then captures for the pull request, before and after side by side, at 1280x720 with the Vietnamese client:
   - `cast_day`, `skill_cast_day`, `skill_cast_night`, `combat_sword`, `plates_fight`
   - `windup_savanna`, `windup_tundra`, `windup_night`, `windup_far`
   - the sheets of attack phases of monsters and bosses
   - `shots_day` and `shots_night` (new: a shot of a monster in the air near the hero; if the capture subjects cannot wait for one, a small addition to `CaptureSubject` is allowed)
4. ADR-164 with D1 to D5, a dated line in ADR-036 D10, and the rules that changed in the documents of the declared paths. The table of shots stands in `docs/art/combat-animation.md`, once.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): what is shown when is a pure function of time and state, apart from the class that draws it; the memory of shots, the table and the painters are separate classes; a rule stands once.
- A constructor written here has at most seven parameters, one you touch no more than today (`RemoteActorPresenter` has nine). Partial files are no split.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation unless a test needs it.
- 0 bytes per frame in steady state; the budgets of D12, measured with `CARBON_FRAME_STATS` on `smoke_fight` and `cast_day` against the base.
- No wire, stored-form or server code change; no new package or project. Recorded runs may change only where a shot's number or a sheet's sound is written; show these lines in the pull request.
- Neighbours: 326 part 1 gives `SpriteVfxLayer`, `SpriteVfxPass`, `DebrisParticleEmitter` and `CombatFeedbackTracker` one way to forget, and 317 changes the last one too. Start from what has landed; the memory of shots forgets the same way.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist, a recording) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] Reduce Motion, Reduce Flashes and Low do what D10 says, each with a test or a capture.
- [ ] The pull request shows the pictures of task 3 and the frame figures of base and branch.
- [ ] No existing assertion got weaker, except those that pin what D5, D7 and D11 remove; the pull request names each. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The poses of monsters and the form and timing of their zones (318)
- Damage, speed, reach and hit radius of shots; the owner of a shot on the wire
- Signs for weakness and blindness on other figures (they need a new bit in the packet)
- How trees, rocks and houses break; the breakthrough; new sounds and new sheets
