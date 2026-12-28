# ADR-204: Several heroes, one home

- **Date**: 2026-12-28
- **Status**: Accepted (by delegation of the owner, prompt 377)
- **Scope**: `contracts/`, `engine/Carbon.Maps/Building/Structures/`, `server/`, `desktop/`
- **Amends**: [ADR-074](ADR-074-profile-first-skin-and-direct-world-entry.md) (D1: one character per account; D3: the way into the world)

## Context

ADR-074 gives every account one character. In a world of their own an owner who wants to try another look or another way of playing has to give up what they built, or make another world and lose the home they have. The owner of a local world is one person at one keyboard, so their characters are not strangers to each other.

## Decision

- **D1 — How many.** The account `local` of a local world may have five characters. A server keeps one per account, and so does a guest of an open world (ADR-203). A world of one life (ADR-202) keeps one.
- **D2 — Choosing.** A world with one character is entered as before, with no further page. With more, the client shows each with its figure, name, realm and power (SM), the one played last first and chosen. "New hero" there asks for a name and a look. The server lists the characters in that order.
- **D3 — Changing over.** "Change hero" in the menu of an own world leads to that page, also with one character, without stopping the world. The one left is saved as on leaving, and the one chosen enters as on entering; the sign-in stays. It is `IdentityOpCode.LeaveHero`, refused with a reason in a fight, in a rift or the tower, while anybody else is in the world, and to anyone who is not the owner.
- **D4 — Each their own.** Each character keeps its own name and look, names are unique in the world, and entering never changes a character's look: for the owner's characters the server takes no look from the client. A server and a guest keep the behaviour of ADR-074 D3.
- **D5 — One household.** What the owner's characters build, plant, lock or sleep in is one owner's, both ways, for what stands and what comes after, without leave. One rule, `Household` in `engine/`, says whose a character's things are: every member owns under the id of the first, so each check of ownership stays a comparison of two ids, and no structure holds a list of characters. The server sends that id with the entry (`SelectCharacterReply.OwnerId`), so the client's prediction asks the same. A guest stays a stranger.
- **D6 — What stays with each.** Bag, gold, diamonds, SM, TN, skills, quests, pets, home bed, codex and explored map belong to the character. Hand-overs go through a chest at home. A deed of one character stays theirs too: the chest of a freed outpost still names who fought (ADR-205) by character, not by household.

The wire gains one client packet and one field of the entry reply. The characters after the first carry a new trait, `CharacterTraits.LaterHero`, so the household is found again from the stored rows; no schema and no version number changes (the owner's word: no compatibility with older versions is kept).

## Alternatives considered

- **A list of allowed characters on every structure.** Rejected: every check would have to know about households, and what stood before the second character would need rewriting.
- **Marking the household in the build permissions.** Rejected: a permission is given and taken back by a player, and this is neither.
- **One shared purse or bag.** Out of scope: a chest at home does it.

## Consequences

- What the first character built belongs to the household at once. The household hangs on that character's id, so deleting characters, which is out of scope, would have to keep it.
- A server that runs the owner's database as a public server gives the household nothing: there is no `local` account to hold it.
