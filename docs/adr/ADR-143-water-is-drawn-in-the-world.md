# ADR-143: Water is drawn in the world, not over the screen

- **Date**: 2026-12-25
- **Status**: Accepted on the owner's delegation
- **Amends**: [ADR-032](ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md) D13. Its other decisions stand.
- **Scope**: `desktop/`

## Context

ADR-032 D13 draws surface caustics and square bubbles over the screen. They lie on the figures and the interface alike, stay put while the world scrolls under them, and show water where the view holds land.

## Decision

- **D1 — Nothing of the water is drawn in screen space but the tint, the fog and the shafts of D13.** The caustics and the bubbles on the screen are removed.
- **D2 — What they showed is drawn in the world, in art pixels.** A diver breathes bubbles from the mouth and sees light on the sea bed; the surface carries glints of the sky and, at night, the moon's lane. The rules are in [look.md](../art/look.md#water).

## Alternatives considered

- **Keep the screen effects and mask them to water.** A mask over a moving camera costs a pass, and the effects still would not move with the world.

## Consequences

- Light on the water stays with the water it lies on.
- No wire or save format change.
