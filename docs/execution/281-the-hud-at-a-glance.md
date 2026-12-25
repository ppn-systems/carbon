# 281 — The HUD is read at a glance

> **Type:** fix
> **Scope:** desktop
> **Depends on:** 234, 240, 257, 264, 265, 268
> **ADR:** none (docs/art/look.md and ADR-111 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Character/SkillBarWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/PinnedTrackerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Quests/QuestTrackerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyTrackerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Party/PartyFrameWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Party/PartyLayout.cs`
> - `desktop/Carbon.Desktop.Hud/StatusEffects/StatusEffectStripWidget.cs`
> - `desktop/Carbon.Desktop.Hud/StatusEffects/StatusEffectStripLayout.cs`
> - `desktop/Carbon.Desktop.Hud/HudColumnLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Bosses/WorldBossWidget.cs`
> - `desktop/Carbon.Desktop.Hud/GuildWars/GuildWarWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Targeting/PlayerTargetWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Targeting/MonsterTargetWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Banners/DamageVignetteWidget.cs`
> - `desktop/Carbon.Desktop.Hud/ItemCells/ItemCardStats.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`
> - `docs/art/hud-ui.md`
> - `docs/screenshots/**`

## Context

What a player needs in a fight is the hardest to read. SkillBarWidget (186-386) puts key (0.72), '8.0s' (0.92), rank dots, mana cost and icon into one small slot and lays a veil over them (skills_cooldown). PinnedTrackerWidget (96-121) cuts the names of ingredients to half a column. QuestTrackerWidget gives the title what the key cap and the word for handing in leave: 'Củi cho đêm đ..'. In PartyFrameWidget (80-111) RealmTop is the bottom of the mana bar, so 'Hắc Ấn' touches it, and 'Mất kết nối' reads as part of the next row (party_away). The plate of the status strip is as wide as the column for one icon. WorldBossWidget is 104 high in every phase. GuildWarWidget draws OrnateHighlight with a full gold border. DamageVignetteWidget falls to alpha 40 at low health and gives way to poison, slow and blindness (vitals_low). ItemCardStats compares an item with itself when it is the worn one and leaves an empty column (enchant_hover, p2p_win).

The names in brackets are capture scenarios of `tools/screenshots/scenarios.txt`; take them first, on the base, and look at them.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

Ten rules every prompt of this round follows. They stand in `docs/art/look.md` as well.

NAME: "Warm lantern, night glass". A crisp pixel world under one upper-left light; calm dark glass with one ember accent over it. It extends `docs/art/hud-ui.md` (night glass) and keeps ADR-051 (pixel grid) and ADR-068 (night darkness).

1. TWO LAYERS, NEVER MIXED. World = square art pixels on one grid (one art pixel = GeometryBatch.MinLineThickness, about 1.5 world units at 900p): figures, items, plants, tiles, shadows on the ground, hit effects. Smooth = panels, text, light map, fog, vignette. No smooth circle or thin vector line on a figure or on the ground; build it from cells, or from an ellipse with a hard edge.
2. LIGHT COMES FROM THE UPPER LEFT. Highlight on top and left, shade on bottom and right, also when a figure is mirrored. The ground shadow is blue-violet #121628, never pure black.
3. SHADE BY HUE. Light bands turn to warm yellow, dark bands to blue-violet. Every material has at most 3 values plus outline.
4. OUTLINE. Figures, items and props have a one-pixel near-black outline (#0F172A or #141824). Rarity, forge and element colour never replace it; they sit outside it or in the highlights.
5. PALETTE. UI: glass #0B0F18, hairline white alpha 30, ember #D67A3E (the action or the active thing), text #ECF0F5, muted #98A3B4, brass #E0CA98, good #60A880, warning #BE9C62, bad #BC4C52. World: saturated focus (fire #FF9A3C, waystone #6FC8FF) on calm ground. Rarity: #5CB868, #4C92E6, #B068E2, #EEA034.
6. SILHOUETTE FIRST. Species, armour piece, icon and skill are told apart in solid black at game size. Colour alone never carries meaning.
7. EMPTY SPACE IS CALM, DETAIL COMES IN CLUSTERS. No evenly scattered marks: groups with bare ground between them. One focal point per screen; the HUD never outshines it.
8. MOTION HAS WEIGHT. Anticipate, strike, settle. UI enters in 160-220 ms (ease-out-back, s = 1.4) and leaves in 110-150 ms (ease-in). Positions snap to whole pixels. ReduceMotion stops slides, scaling, bounce and kicks and leaves fades; nature's sway of up to 2 art pixels stays. ReduceFlashes scales white flashes to 35 % and turns pulses into a steady state.
9. SHAPE OF THE UI. One plate, one text scale set (UiMetrics), 8 px grid, right edges at vw-16. Meaning is a 3 px bar on the left or under a cell, never a coloured full outline. No ornament.
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new draw call per frame, at most +0.3 ms CPU p50 on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1.** A skill slot has two states. Ready: icon, key at upper left, mana cost at lower right. Waiting: icon at 35 %, veil, and one number in the middle at 1.15 in #ECF0F5; no cost, no dots, no 's'. From 10 s whole seconds, under 10 s whole seconds, under 1 s one digit after the point. Rank dots move to the tooltip.
- **D2.** A pinned recipe shows one row of cells: icon 20 px with 'have/need' under it, good #60A880 when met, else #ECF0F5. At most 6 cells. Names go to the tooltip. The line for station and fee stays.
- **D3.** Quest and bounty titles take two lines before they are cut. The word for handing in goes to the line of the goal. The key cap stays.
- **D4.** Party: 3 px between the mana bar and the realm. A member who is away or down shows it on the line of his own name, and his bars are drawn at 40 %. Rows are 6 px apart.
- **D5.** The plate of the status strip is as wide as its icons + 8 px, aligned to the right. The column below does not move.
- **D6.** The boss card is as high as its lines + 12 px. It tells its height to the column.
- **D7.** The war card is a HudPlate with a 3 px bar on its left in the colour of the leading side. Colours #4C92E6 (own) and #BC4C52 (enemy); shape and word stay.
- **D8.** Low health: the edge beats between alpha 90 and 170 in 1.1 s, and the health bar of the hero gets the same beat on its fill. Under poison, slow or blindness the outer 2 of 8 bands stay red. ReduceMotion or ReduceFlashes: steady 130.
- **D9.** An item card compares only with another item in the same slot. Without one, the delta column takes no width.
- **D10.** The bar of a target card ends 4 px above its buttons.
- **D11.** Each text is formatted once per change (CachedText). Low is the same. Budget: at most 200 vertices more, no new draw call, 0 bytes a frame.

## Tasks

1. Captures of today, then the tests named here, red first where they name a fault:
   - A_waiting_skill_shows_one_number_and_no_cost
   - A_pinned_ingredient_shows_its_icon_and_count_uncut
   - The_longest_quest_title_of_both_languages_fits_two_lines
   - A_member_who_is_away_shows_it_on_his_own_row
   - The_strip_is_as_wide_as_its_icons
   - The_boss_card_is_as_high_as_its_lines
   - Poison_does_not_hide_low_health
   - An_item_is_not_compared_with_itself
   - No_bar_touches_a_button
   - The_column_allocates_nothing_in_a_frame
2. The decisions, one per commit, each with the old code deleted in it; take captures often, look at them at full size, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client, 1280x720, day and night where it matters:
   - skills_cooldown
   - hud_day
   - hud_night
   - column_pinned
   - quest_first
   - bounty_done
   - party_away
   - party_fight
   - war_boss
   - war_offer
   - target_monster
   - target_villager
   - target_actions
   - vitals_low
   - status_strip
   - status_wrap
   - enchant_hover
   - p2p_win
   - vitals_low_poison (new: CARBON_DEBUG_START_HOUR=11 CARBON_DEBUG_STATUS_EFFECTS=v1;poisoned:110000:2:2 | CARBON_WEATHER=clear CARBON_UI_PREVIEW=vitals-low)
4. The rules that changed in the documents of the declared paths.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): what is shown when is a pure function of time and state, apart from the class that draws it; a rule stands once.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation unless a test needs it.
- 0 bytes per frame in steady state; budgets as decided, measured with `CARBON_FRAME_STATS` on the scenes of task 3 against the base.
- No wire, stored-form or server change; no new package or project.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] Reduce Motion, Reduce Flashes and Low do what the decisions say, each with a test or a capture.
- [ ] The pull request shows the pictures of task 3 and the frame figures of base and branch.
- [ ] No existing assertion got weaker. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The lost status effects at entry (direct fix, see left)
- Words in the language files
- Hotbar and vital plates
- Order of the column and its elements (275)
- Settings
