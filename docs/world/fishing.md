# Fishing

Cast a rod at water, wait for the bite, reel in. Decided by [ADR-083](../adr/ADR-083-fishing.md). Numbers live in `resources/config/fishing.json`, which the server never sends to clients.

## Flow

1. Hold a rod and use the primary action on a water tile. The tile must be within `castRangeTiles` and in line of sight.
2. The server rolls the wait for the rod and pushes `FishingChangedEvent` (`Waiting`). The client shows the line and the float.
3. When a fish bites, the server pushes `Bite`: the float goes under, a mark appears and a splash plays.
4. The same action reels in. Within `reelWindowSeconds` of the bite, counted in server ticks, the fish is caught. Earlier or later loses the turn.

Moving, changing the hotbar slot or the held item, taking a hit, dying, opening a trade or leaving the world cancels the cast. A second cast while one runs is refused. Cast state is not saved.

The client says when a line comes back empty: the fish got away, or the cast was cancelled. A catch is said by the item gained; with a full bag the client says the fish is at the fisher's feet.

A catch goes to the bag. With a full bag it drops at the fisher's feet, claimed by them like monster loot. Each catch wears the rod by one; rods are repaired like other tools.

## What one sees

- Whatever can fish is a rod: its line shows however the art carries it. Nobody sits or sleeps with a line out.
- A rod rests on the shoulder, tip up and behind (`heldRest` = `rod`), and never crosses the face. With a line out both hands hold it before the body and it points over the water.
- The line starts at the far end of the rod as it is drawn.
- **A cast:** the rod goes back and whips, the float flies an arc for 0.45 s and lands in a ring with a few drops and a quiet splash.
- **Waiting:** the float bobs and the line hangs slack. Now and then, never in the first 2.5 s, the float twitches: a nibble. It is only a picture, drawn from the float's tile and the clock. It is no sign of the bite, it has no sound, and a player who reels on it gets nothing.
- **A bite:** the float goes under, drops and quick rings break the water, a mark stands over the float and a splash plays. The line pulls taut and trembles, the rod's tip bends to the water and a shadow circles under the float.
- **A catch:** the shadow, sized by the fish's rarity, is drawn in; the fish breaks out of the water and arcs to the angler, who holds it above their head for 1.4 s under a plate with its name and rarity. Walking or casting again ends this at once.
- **No fish:** a reel before the bite brings the line back with a bare hook; a reel too late snaps the line, the rod springs straight and the float drifts off and sinks; a cancelled cast is wound in quietly. The notices say which it was.
- Under `ReduceMotion` there is no arc, nibble, tremble or drop, and float, line, mark, shadow and held fish stand still. `ReduceFlashes` leaves out a rare catch's glints. `Low` draws the rod, line, float, mark, held fish and plate only.
- Apart from the nibble, nothing on screen says more than the server has.

## What others see

Decided by [ADR-153](../adr/ADR-153-others-see-a-cast.md). Whoever has an angler in view sees their cast drawn like their own: the throw, the float and line, the nibbles, the catch leaping and held up, the hook coming back bare, the line snapping or being wound in.

- The server sends them `AnglerSeenEvent` when the line is thrown and when it ends: two messages for a cast. One who arrives while a line is out is told that it lies there.
- **They are not told of the bite.** A bite is the angler's to answer within `reelWindowSeconds`; told to others, a second client beside them could answer it, or call it out. So a catch and a fish that got away begin, for them, with half a second of the bite as it ends.
- The fish is named only once it is landed.
- The mark over the float, the catch's name plate, every sound and every notice are the angler's alone.
- An angler outside the view is drawn while the float of their line is in it. A name over the head moves up so as not to cover a held fish.

A rod's art lists in `shapes` what the hand holds and in `iconShapes` what only the icon shows (the coiled line and float). The code is in `desktop/Carbon.Desktop.Rendering/World/Fishing/`; `tools/screenshots/filmstrip.sh` draws `fishing.png` and `fishing_ends.png`.

## Server authority

- Waits and species are rolled on the tick with the secret gameplay key (domain `Fishing`, [ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)).
- No packet names the species or the wait before the catch.
- A cast needs the line of sight a strike needs ([ADR-144](../adr/ADR-144-what-stops-a-body-and-what-hides-a-target.md)): water never hides water, but rock, a step in height, a tree and a building do.

## Rods

| Rod | Wait (s) | Craft |
| :--- | :--- | :--- |
| Wood | 6–12 | hand: 3 wood logs, 1 rope |
| Iron | 5–10 | forge: 2 iron ingots, 2 wood planks, 2 rope |
| Crystal | 4–8 | forge: 3 mana crystals, 2 steel ingots, 2 silk thread |

A better rod also lands every fish a worse rod lands. In rain or a thunderstorm an angler under the open sky waits 20 % less ([weather](weather.md)).

## Fish

The water depth tier is that of the tile under the float; the biome is the one under the fisher. Sale is what a trader paying 35% gives.

| Fish | Water tiers | Hours | Rod | Base price | Sale | Recipes |
| :--- | :--- | :--- | :--- | ---: | ---: | :--- |
| Minnow | all | all day | wood | 2 | 0 | grilled fish, fish stew |
| River perch | shore to medium | 06–18 | wood | 3 | 1 | grilled fish, fish stew |
| Mud carp | shallow to deep | 18–06 | wood | 2 | 0 | grilled fish, fish stew |
| Silver herring | medium to abyss | all day | wood | 3 | 1 | grilled fish, fish stew |
| Moon eel | shallow to deep | 19–05 | iron | 4 | 1 | grilled fish, fish stew |
| Sun bass (warm biomes) | shore to medium | 09–17 | iron | 6 | 2 | two grilled fish |
| Deep grouper | deep, abyss | all day | crystal | 5 | 1 | fish stew (two) |
| Abyss angler | abyss | 20–04 | crystal | 15 | 5 | grilled fish, fish stew |

Raw fish are food that can poison and spoils into rotten food. Grilled fish and fish stew are cooked dishes (recipes 193–200).

## Gold

Fishing must stay at or below half of monster hunting gold (ADR-083 D6, amended by [ADR-186](../adr/ADR-186-the-long-way-up.md)), whether the fish are sold raw or cooked into dishes and sold. A rod is checked from the bands of [`balance/gold-bands.csv`](../balance/gold-bands.csv) where a hero can come by it: the wood rod in every band, the iron rod from 8–19 on, the crystal rod from 20–34 on. A better rod given to a new character may earn more than that until stage 8.

The check takes the best mix of raw sales and recipes over any water, hour and biome, reeling the moment a fish bites, paying the station fee, with cooking and growing taking no time. Wheat, berries and mushrooms count as free, because a player can grow or pick them.

| Rod | Best gold per hour, raw or cooked | In rain |
| :--- | ---: | ---: |
| Wood | 55 | 69 |
| Iron | 86 | 108 |
| Crystal | 108 | 135 |

With the current prices the best hour of cooking earns no more than the best hour of selling raw: dishes are for eating. `FishingTableTests` fails a config change that breaks the limit.
