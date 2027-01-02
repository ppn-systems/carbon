# ADR-226: Gems to level five

- **Date**: 2027-01-02
- **Status**: Accepted (by the owner on 2027-01-02)
- **Amends**: [ADR-093](ADR-093-gem-sockets.md) (D2, D5), [ADR-099](ADR-099-gem-cutting-packet.md) (D1), [ADR-198](ADR-198-more-gems.md) (D1, D5, D6)
- **Scope**: `contracts/Carbon.Contracts.Items`, `engine/Carbon.Items`, `engine/Carbon.Economy`, `server/`, `app/`, `resources/`

## Context

Three equal gems combine into one of the next level at a forge, up to level III. The owner wants gems that go on growing by combining, and did not know that combining exists, so it is too well hidden.

## Decision

- **D1 — Levels IV and V** for all twelve kinds. Three equal gems give one of the next level, as before, without failure. A level V gem is 81 of level I.
- **D1a — Combining costs gold** (added by the owner on 2027-01-02). One combination costs by the level it makes: II 20, III 60, IV 200, V 600 (`gems.json:combineGold`, each above the one before). A level V gem made from level I costs 2,280 gold in all. The server takes the fee and the gems in one step, or nothing, booked as `CurrencyReason.Socketing`. `Ghép hết` makes as many as the gold pays for, lowest levels first. Cutting stays free.
- **D2 — Values.** Level IV gives about 1.4 times and level V about 1.8 times what level III gives, for each kind in weapon and armour.
- **D3 — The limit moves.** A full set of level V gems may raise the speed of killing and the staying power by at most 14 % each; full sets of level III keep their 8 %.
- **D4 — Where they come from.** IV and V come from combining alone, and from the chests high up in the tower (ADR-225).
- **D5 — The things.** Items 554 to 577, in the order of `gems.json`, level IV before V.
- **D6 — A tab of its own** (changed by the owner on 2027-01-02). The forge window has a fourth tab, `Ghép Ngọc` / `Combine Gems`, and combining and cutting rough gems are done there; the socket tab sets, removes and drills. The tab shows the kinds the bag holds with what one has of each, the held levels of the chosen one (the owner asked on 2027-01-02 that neither tab shows a gem one does not have; the socket tab follows the same rule, and the rough gems show only while one is carried), three gems of a level running into the next, what the gem gives now and after in a weapon and in armour, `Ghép` and `Ghép hết` with their fees, and `Cắt` for rough gems. It opens on what can be combined now and wears a small mark when something can be. The socket tab offers the way to it for the gem it shows. A gem's card says that three make the next and where.
- **D7 — One packet more.** `Ghép hết` is `CombineAllGems` (`ItemOpCode.CombineAllGems`, `0x50B8`), a request that names the kind alone. The server answers it with the shared mutation result, as it does `CombineGems`.

## Alternatives considered

- **Ten levels.** Rejected: 19,683 gems of level I for the last, and steps too small to feel.
- **A chance to fail.** Rejected: sockets never destroy anything (ADR-093 D4).

## Consequences

- Loose gems keep a use after the last socket is filled.
