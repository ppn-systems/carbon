# ADR-226: Gems to level five

- **Date**: 2027-01-02
- **Status**: Accepted (by the owner on 2027-01-02)
- **Amends**: [ADR-093](ADR-093-gem-sockets.md) (D2, D5), [ADR-198](ADR-198-more-gems.md) (D1, D5, D6)
- **Scope**: `engine/Carbon.Items`, `engine/Carbon.Economy`, `app/`, `resources/`

## Context

Three equal gems combine into one of the next level at a forge, up to level III. The owner wants gems that go on growing by combining, and did not know that combining exists, so it is too well hidden.

## Decision

- **D1 — Levels IV and V** for all twelve kinds. Three equal gems give one of the next level, as before, without gold and without failure. A level V gem is 81 of level I.
- **D2 — Values.** Level IV gives about 1.4 times and level V about 1.8 times what level III gives, for each kind in weapon and armour.
- **D3 — The limit moves.** A full set of level V gems may raise the speed of killing and the staying power by at most 14 % each; full sets of level III keep their 8 %.
- **D4 — Where they come from.** IV and V come from combining alone, and from the chests high up in the tower (ADR-225).
- **D5 — The things.** Items 554 to 577, in the order of `gems.json`, level IV before V.
- **D6 — Easy to find.** The forge's gem page shows combining as an action of its own: every kind as a row of its five levels, how many one has and needs, `Ghép` for one and `Ghép hết` for all it can make of the kind. A gem's card says that three make the next and where.

## Alternatives considered

- **Ten levels.** Rejected: 19,683 gems of level I for the last, and steps too small to feel.
- **A chance to fail.** Rejected: sockets never destroy anything (ADR-093 D4).

## Consequences

- Loose gems keep a use after the last socket is filled.
