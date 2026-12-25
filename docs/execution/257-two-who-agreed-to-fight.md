# 257 — Two who agreed to fight

> **Type:** feat
> **Scope:** `desktop`, `tools`, `tests`
> **Depends on:** 178, 185, 236, 250 (merged)
> **ADR:** none (only the picture; ADR-084 and ADR-097 stay)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Duels/**`
> - `desktop/Carbon.Desktop.Hud/Invitations/**` (new)
> - `desktop/Carbon.Desktop.Hud/PlayerTrade/PlayerTradeInviteWidget.cs`, `PlayerTradeGlyph*.cs`
> - `desktop/Carbon.Desktop.Hud/Elements/{DuelNoticeElement,TradeInviteElement,HudColumn,DuelBannerElement}.cs`
> - `desktop/Carbon.Desktop.Hud/{HudComposition,HudElement,HudUiState}.cs` and the stack of the top cards
> - `desktop/Carbon.Desktop.Hud/Text/**`
> - `desktop/Carbon.Desktop.Rendering/World/Arenas/**` (new)
> - `desktop/Carbon.Desktop.Rendering/World/WorldSceneRenderer*.cs`
> - `desktop/Carbon.Desktop/Gameplay/{Duels,PlayerTrade,Parties}/**`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`
> - `desktop/Carbon.Desktop.Audio/**` (cues that exist, no new sound file)
> - the two language files of the client
> - `tools/screenshots/**`, `docs/screenshots/two-who-agreed/**`, `docs/duels.md`, `docs/art/hud-ui.md`
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

A duel is the one fight two players choose, and it is the plainest picture in the game. Read on master f66633ad7; nothing was built for this prompt. Check each statement before you act on it. Where the code differs, keep the intent and say so in the pull request.

- `WorldSceneRenderer.Duel.cs` draws the ring as two smooth circles and 24 red squares that turn. It appears and goes in one frame. Rule 1 forbids smooth lines on the ground.
- `WorldSceneRenderer.GuildWar.cs` draws the three flags of a war as a smooth circle, a bar and a flat square, triangle or ring. The same rule.
- `DuelWidget` is a static class of about 160 lines that lays out, draws and measures the notice above the minimap, the countdown and the way back. The countdown is the clock text `0:03`. "Return to the ring" is written twice at once. The fighters' health is nowhere: one must select the other player to see it.
- The trade request (`PlayerTradeInviteWidget`) is the same card a second time, with its own rectangles, colours and bar. A party invitation has no card at all, only a line in the chat.
- `DuelInteraction` works out where the notice stands (`TradeInvite is not null ? … : 0`), and so does `HudColumn.DuelNoticeTop`. It also reads `DateTimeOffset.UtcNow`, though it could be given a clock.
- A duel ends with one line of text.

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

The owner's coordinator decided the following; do not ask, and do not widen it.

**D1. One invitation card.** `Invitations/InvitationCard` shows who asks, what for (a glyph and a short word: trade, duel, party), the time left as a bar, and the buttons. Trade, duel and party use it; the two copies go. The cards stand under each other above the minimap in the order they came, at most three; each knows only its data. One class owns the places (`InvitationStack`), and both the drawing and the click ask it. Plate, buttons, type sizes and motion are the shared parts (`HudPlate`, `MenuButtonStyle` or the round icon buttons of the windows, `UiMotion`). A long name ends in an ellipsis and is whole on hover; no marquee. The chat line stays as it is and goes with the card, as since prompt 250.

**D2. What waits and what runs are two pictures.** The card is only for an invitation, one's own that waits included (then: the name, "waiting", one button to take it back). From the countdown on the duel is a banner at the top centre (`ITopBanner`, in the stack of the other top cards): both names, both health bars running toward the middle, the clock between them, a small button to give up at the end of the own side. The own side is left. A bar shows the loss as the vitals do (a pale remainder that follows). The opponent's health comes from the entity in view; out of view the last known value stays and is dimmed. No new packet.

**D3. The ring is made of the ground.** `World/Arenas/DuelRingPresenter` with a painter of its own. The edge is a true circle, for the server measures a true circle; it is built from art pixels on the grid, never a smooth line: a trodden line with short chalk strokes and gaps, eight low stakes with a strip of cloth, highlight upper left, shadow on the ground. The stakes stand among the figures in depth (those in front of a figure cover it), or they are low enough never to need it: choose what looks right and say it. Countdown: the line draws itself from the two fighters outward, stake by stake with each second. Fight: it is calm. When a fighter comes within 2 tiles of the edge the nearest part brightens; outside, the part nearest to them burns ember. End: it breaks into dust from the loser's side and is gone in 0.6 s. Nothing pulses with ReduceFlashes, nothing slides with ReduceMotion. At night the stakes carry a faint light of their own only if the lights of the renderer allow it within the budget; otherwise the line must still be read in the dark.

**D4. Three, two, one, fight.** One big number a second, in the display type, a strike in 0.12 s and a settle; then the word for "fight" for 0.6 s with the sound that `duel.start` uses today, or the nearest cue in the catalogue. Outside the ring: one line and one number, once, not twice.

**D5. An ending one can feel.** Victory, defeat or draw as one word under the banner for 1.6 s with the name of the other, the bars standing at their last value, then the banner leaves. A victory uses the achievement's or the level's spark in brass, a defeat none. The result line of the notices is dropped for the three endings only and stays for every refusal. The strings for the word are new in both languages; Vietnamese is written first and read by its length in the capture.

**D6. The flags of a war stand on the same ground.** `World/Arenas/WarFlagPresenter`: a real pole with a cloth that hangs and moves with the wind (`WindField`), built from art pixels; own, enemy and nobody differ in shape as today and in colour second (square, swallowtail, bare pole with a knot). The ring of the flag uses the painter of D3. Who holds the flag changes with a drop and a raise of the cloth in 0.5 s.

**D7. In parts.** `DuelWidget` and the two partial files of `WorldSceneRenderer` go. Each new class has one task; layout, state and drawing are apart, as in the windows of 178. `DuelInteraction` keeps requests and phases, the capture automation becomes a class of its own. The time comes from the frame, not from the PC clock.

## Tasks

1. Tests first, red on today's code: the places of zero to three cards and the click that meets the card that is drawn there; an invitation that runs out while another waits; a party invitation has a card and its two buttons send what the chat's buttons send; the banner's two bars with an opponent out of view; the number of the countdown for each second and "fight" exactly once, also when the state packet comes late or twice; one line for the way back; every ring pixel lies within one art pixel of the server's radius; the ring is gone 0.6 s after the end and at once when the world is left; each of the three flag shapes differs in solid black; no allocation in a steady frame with a banner, ring and three cards.
2. D1 and D7 for the cards. 3. D2, D4 and D5. 4. D3. 5. D6.
6. Scenarios (never at the end of the file, names of 18 letters at most): the duel invited, counting, fighting, one outside the ring, won, at noon and at midnight; three cards at once; the war flags with all three owners. A film of the ring from the countdown to the end.
7. `docs/duels.md` (what one sees) and `docs/art/hud-ui.md` (the card, the banner). Pictures before and after in `docs/screenshots/two-who-agreed/`, in Vietnamese and English, at 1600 x 900 and 1280 x 720.

## Constraints

- No wire change, no server change, no new asset file. The server's radius and clocks are shown, never worked out again.
- Budget of rule 10: at most one draw call more than master in the scene `duel_ring`; +0.3 ms CPU p50; no bytes in a steady frame. Low draws the ring without motion.
- Running next to this: 254 (sky and light, `WorldSceneRenderer.cs`), 217 and 216 (one line in it), 253 (server side of trade and duel), 177 (windows). Keep your change in shared files to the call.

## Definition of done

- All decisions hold, each with a test or a picture named in the pull request; the tests are shown red without the change.
- `DuelWidget`, `PlayerTradeInviteWidget` and the two partial files are deleted and nothing names them.
- You have looked at every picture yourself, at game size and enlarged, and improved until it is beautiful: the ring reads as something people stamped into the ground, and the banner outshines nothing but belongs to the fight.
- Frame figures before and after for `duel_ring`.

## Verification

`tools/ci/verify.sh --merge-master`, the captures above, the Desktop suite, the Architecture suite.

## Out of scope

- What bystanders see of a duel (needs the wire). Duel rules, distances, damage. The war's status strip and its window. Guild invitations, which wait in the social window.
