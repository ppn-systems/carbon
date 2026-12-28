# 379 — Asleep in the bed

> **Type:** `feat`
> **Scope:** a key hint at the bed, a sleeper who lies in it, and a rest that others see
> **Depends on:** nothing; 375 part 1 (sleeping together, #862) merges during the work
> **ADR:** 206, amends ADR-018
> **Closes:** [ppn-systems/carbon#866](https://github.com/ppn-systems/carbon/issues/866)
>
> **Declared paths:** `contracts/`, `server/`, `desktop/`, `resources/`, `tests/`, `tools/`, `docs/`

## Context

The owner played it and said: near a bed, show the key **T**; and let one lie in the bed, since now one lies just anywhere.

What the code says (verified):

- `PlayerRest.LieOrSit` looks for a bed within `bedReachTiles` (1.6) and sets `RestMode.Sleeping` or `SleepingComfortable`. The body stays where it stood, and the client plays the rig's `sleep` clip there: a sleeper lies on the floor beside the bed.
- The server knows the bed (`PlayerState.RestBedTileX/Y`); no client is told of it.
- Nothing at a bed says that a key does something. `InteractionPromptWidget` draws "[key] words" for the one target of the **interact** key. Resting has a key of its own, `GameAction.Rest`, T unless rebound.
- `RestMode` reaches only its own player (`PlayerStatsChangedEvent`). `ActorFooting.Remote` passes `RestMode.None`, so a friend who sleeps or sits is drawn standing (issue 866).
- `TryFindBed` measures single tiles, and a bed is 1 × 2 tiles, in four rotations. Two players can sleep in one bed.
- `ActorVisualEffectMask` has one bit left. Do not spend it on this.

Look yourself: how the bed tile found relates to the origin and the rotation of the piece; what else is drawn where the figure stands (name, health bar, shadow, Zzz ring, light, chat bubble, pet); in which order beds and actors are drawn.

## Decisions

- **D1, the hint.** Within reach of a bed in which one could lie, the bed shows "[T] Nằm ngủ" / "[T] Lie down" in the look of the interact prompt, with the key as it is bound. While lying it says "[T] Ngồi dậy" / "[T] Get up". The hint and the server use one rule for reach, so the hint never promises what T does not do. A door or a chest nearby keeps its own prompt, and the two never cover each other. No hint while riding, swimming, dead, with a window open, or where nobody rests.
- **D2, in the bed.** A sleeper is drawn in the bed: along it, head on the pillow, the blanket over the body, in all four rotations. The body on the server stays where it stood: no new collision, no moved position to save, and whoever is hit or gets up stands beside the bed at once. Lying down and getting up take a short, eased movement (none with reduced motion).
- **D3, one bed, one sleeper.** A bed holds one player. A taken bed is passed over for another free one in reach. If there is only the taken one, its hint says "Có người đang nằm" / "Someone is lying here" and T sits down as it does without a bed. The rule is asked on the tick, so two presses at once give the bed to one.
- **D4, others see it.** A server event tells everyone in view, and the player themselves, the rest mode and the bed when they change; whoever comes into view later learns it with the entity. It is not a column of the delta batch: it changes seldom. Sitting is shown too. Anything that ends the rest (a step, a blow, death, a broken bed, leaving) ends it for the others in the same tick.
- **D5, what goes with the figure.** Name, health bar, Zzz, bubble and shadow follow the figure into the bed. Clicking a sleeper finds them where they are drawn.
- **D6, no bed.** T away from a bed sits down as today.
- By the owner's word no version number is raised and nothing old is supported.

## Definition of done

- [ ] ADR-206 is written before the wire changes.
- [ ] Tests on the server: the bed of a sleeper is told to those in view and to one who comes later; every end of a rest is told; two at one bed; a second bed in reach; the last tile of reach, from both tiles of the bed.
- [ ] A test holds the hint and the server to the same rule of reach.
- [ ] A live scenario with two real clients: one lies down, the other sees them in the right bed, then sees them get up.
- [ ] Captures, in both languages where there are words: the hint; a sleeper in each of the four rotations, close enough to judge; two players asleep in two beds, seen by one of them; a taken bed; one sitting friend. **Look at each**: head on the pillow, feet inside the frame, blanket over the body, nothing floating.
- [ ] No allocation on the tick or in the frame.
- [ ] `docs/gameplay` says how one sleeps now, and the quest text of the first night still fits.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Villagers in beds, double beds, new beds, a sleeping bag, any change to when a night passes.
