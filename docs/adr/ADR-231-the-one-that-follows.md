# ADR-231: The one that follows

- **Date**: 2027-01-02
- **Status**: Accepted (by the owner on 2027-01-02)
- **Amends**: [ADR-227](ADR-227-a-world-under-the-mines.md) (D10: a ninth species)
- **Scope**: `contracts/`, `engine/Carbon.AI`, `engine/Carbon.Creatures`, `engine/Carbon.Combat`, `server/`, `app/`, `resources/`

## Context

The owner wants the underworld to be frightening and tense. Sounds and shapes at the edge of the light (prompts 477 and 478) are for the eye and ear alone, and a player learns in time that nothing comes of them. One real thing in the dark makes every false sign count.

The server already knows the light of buildings (`Buildings.Lights.IsInLight`) and the light an item gives (`ItemArchetype.Light`), and creatures can lie hidden.

## Decision

- **D1 — One creature, the gloam stalker** (`gloam_stalker`, archetype 155, in Vietnamese "Kẻ Nối Gót"): tall, thin, black against black, with two pale eyes. It lives in all four regions of the underworld and nowhere else.
- **D2 — It comes for the one who is alone and far out.** It begins to follow a player who has been far from every ascent for some minutes, with no other player near. Never more than one follows a player, and after it has gone a long pause follows, whose length cannot be guessed. It comes into being out of sight.
- **D3 — It follows before it strikes.** It keeps beyond the edge of the light, stops when the player stops and goes on when they go on. The player hears its steps and now and then sees its eyes. This lasts at least half a minute, and often it goes away without having done anything.
- **D4 — Light holds it, but not for ever.** It never steps into the light of a building or a fire, or of lava. A carried light keeps it at the edge of its radius, so a better lantern keeps it farther off; without a light nothing does. When it has followed long enough, it makes the carried light sink for a few seconds, and only then can it come. The server decides what is lit and when a light sinks, and tells the player of it as a status effect; how bright a screen is set changes nothing.
- **D5 — The blow.** Against a player in the dark it makes one leap. A sign always comes first: everything falls silent, then a breath, for at least a second, and a step aside, a blow at it or the light of a fire in that time foils it. A leap takes at most a third of full health from a player whose level fits the place, never kills one who is at full health, and cannot be followed by the next for several seconds.
- **D6 — It can be fought.** Struck, it is seen for some seconds. At a third of its health it flees into the dark and does not come back for a long while. Killing it is hard and worth it: experience like a strong foe, a gem more often than others, an entry in the codex and an achievement. It brings no new item.
- **D7 — Where it gives up.** At an ascent, when another player joins, when the player dies or leaves. It starts nothing during the fight with the keeper of the last temple or while the player already fights other monsters.
- **D8 — Fair to see.** Its real signs differ a little from the false ones, so that attentive players learn them. It has no name, bar or mark on a map until it has been struck. What the client is told of it is only what stands within sight, and that it is hidden.
- **D9 — Cost.** It is an ordinary creature with one more state of mind (`AiState.Stalk`). It needs no opcode, no stored data, and nothing where nobody is.

## Alternatives considered

- **Something that cannot be killed and kills at a touch.** Rejected: it frightens once and then only annoys.
- **It only watches and never strikes.** Rejected: players find that out in an evening.
- **A chance that an ordinary monster hunts.** Rejected: an ordinary shape in the light takes the fear away.
- **Made by the client.** Rejected: the server is authoritative, and two players must see the same.

## Consequences

- A better lantern and a fire on the way are worth something below, and going in company is safer.
- The hour's yield of the underworld for a lone player sinks a little; the balance simulation has to show by how much.
- The signs of prompt 477 and those of the stalker have to be tuned together.
