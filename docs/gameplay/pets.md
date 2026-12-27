# Pets

A player tames a common wild beast, and it follows, fights and grows beside them. The decision is
[ADR-104](../adr/ADR-104-pets.md). The numbers are in `resources/config/pets.json`, which is server-only; see [server settings](../technical/server-settings.md) for when a change applies.

## Taming

- Only the species in `pets.json:species` can be tamed. Elite and boss monsters cannot, and neither can a summoned monster, whoever summoned it.
- Only a player who has damaged the beast may bait it, and not while a player outside their party has dealt it more damage.
- Craft **Taming Bait** (`pets.json:treatItem`) by hand; the recipes are in `recipes.json`.
- Weaken a beast below `pets.json:tameHealthFraction` of its health, hold the bait and use it within `pets.json:tameReachTiles`.
- The chance is `pets.json:tameChance`, and each miss adds `pets.json:tameChancePerMiss` for the next try on the same species.
- A bait leaves the bag only when the chance is rolled. A beast that is too healthy, too far, not tameable, or a full
  stable costs nothing.
- A tamed beast leaves no loot, no Power and no kill.

Each species has one trait (`pets.json:species.trait`):

| Trait | What it does |
| :--- | :--- |
| Fetcher | Picks up kill loot reserved for the owner within `PetHabits.FetchTiles` (party shares, dropped gear, season tokens, treasure maps and defence rewards included); never a thrown-down stack, a death drop or unclaimed items. |
| Watchful | Points to the nearest monster within `PetHabits.WarnTiles`. |
| Provoker | Every `PetHabits.DistractionCooldownSeconds` draws its target away for `PetHabits.DistractionSeconds`. |
| Chilling | Its bites slow the target. |
| Glowing | Lights the dark around it. |
| Prospector | Points to the nearest ore within `PetHabits.ProspectTiles`. |

## Stable and care

- The stable has a fixed number of places (`PetRoster.Capacity`), and one pet follows. Pets cannot be traded or sold, and releasing one loses it.
- A pet waits at its owner's heel. While the owner walks, now and then it runs a short way ahead (`PetHabits.DashShortestPixels` to `PetHabits.DashPixels`, for `PetHabits.DashSeconds`) and comes back (`PetDash`), never onto blocked ground, over a ledge or into water it would have to swim.
- Drawn only (`PetSettling`): a pet that has stood for `PetSettling.SitAfterSeconds` sits (slime, moth, boar and golem settle their own way) and looks the way a player within `PetSettling.CompanyPx` looks; out of the water it shakes itself. Reduce Motion holds the sitting pose and leaves the shake and the gladness out; Low has no drops.
- A pet is glad when a fight it took part in is over, and the player's own pet also when it is fed or gains a level: two hops, at most once in `PetGladness.RestSeconds`; a step ends it. A pet with a new level is glad in its new body.
- A pet eats meat, fish or crops (`pets.json:foodItems`). The pet window shows the thing in the player's hand and feeds it;
  with an empty hand **Feed** is off and says why.
- The window shows the stable as one cell for each place and the chosen pet on a stage. A flag marks the pet that is out, a cross a
  knocked out one and "!" a hungry one. A knocked out pet shows the time until it is back.
- A meal and a level gained are seen on the pet: it hops, or its level swells and a ring of light opens.
- Releasing a pet in the window takes a second press on Release; a double click does nothing.
- A full pet starves after `pets.json:hungerMinutes` of following. A hungry pet, with nothing left, follows but neither fights nor grows.
- At 0 health it is knocked out and is whole again after `pets.json:knockedOutSeconds`, also across a relog and whether or not it was sent home or changed for another. A pet never dies.
- A pet grows from its own experience (up to `pets.json:maxLevel`) and is drawn larger at higher levels (`PetSizes.StepOf`).

## Fighting

- A pet attacks what its owner is attacking, or what is attacking its owner, only within `pets.json:engageTiles` of the owner and in
  the owner's line of sight.
- One bite is a share of the owner's own strike (`pets.json:damageFractionMin` to `pets.json:damageFractionMax`), so it stays below a tenth at every stage.
- A pet's kill counts as the owner's for Power, loot and wanted level, once.
- Players can neither hit a pet nor be hit by one.
- The scheduled world boss ignores pets: it cannot hurt them, be slowed or be drawn away. A bite adds to its owner's
  damage share once and does not count as one of the owner's blows.

## Where pets are put away

Duels, the guild war, the challenge tower, rifts, swimming, boats, riding a mount and death put the pet away; it comes back afterwards.

## Controls and wire

- `GameAction.Pets` opens the pet window. A small frame at the top left shows the active pet, and an arrow when its trait has found
  something.
- `SummonPet` (`0x4102`), `DismissPet` (`0x4104`), `FeedPet` (`0x4106`) and `ReleasePet` (`0x4108`), client to server, summon, dismiss, feed and release. `PetsChangedEvent` (`0x4900`) carries the
  stable and the pet that is out. A pet enters view as `EntityKind.Pet`.
- The stable is saved in the `pets` column of the character.

## Screenshots

Captured with `tools/screenshots/capture.sh --lang vi` (`CARBON_DEBUG_PETS=1`, Debug host only).

![A pet beside its owner](../screenshots/gameplay/pet-beside.png)
![A pet fighting](../screenshots/gameplay/pet-fight.png)
![The pet window](../screenshots/gameplay/pet-window.png)
