# Fishing

Cast a rod at water, wait for the bite, strike, then win the contest. Decided by [ADR-083](../adr/ADR-083-fishing.md) [ADR-208](../adr/ADR-208-a-fish-that-fights.md) and [ADR-209](../adr/ADR-209-waters-with-a-character.md). Numbers live in `resources/config/fishing.json`, which the server never sends to clients.

## Flow

1. Hold a rod and use the primary action on a water tile. The tile must be within `fishing.json:castRangeTiles` and in line of sight.
2. The server rolls the wait for the rod and pushes `FishingChangedEvent` (`Waiting`). The client shows the line and the float.
3. When a fish bites, the server pushes `Bite`: the float goes under, a mark appears and a splash plays.
4. The same action strikes. Within `fishing.json:reelWindowSeconds` of the bite, counted in server ticks, the contest begins. Earlier or later loses the turn.
5. [The contest](#the-contest) ends with the fish landed or lost.

Moving, changing the hotbar slot or the held item, taking a hit, dying, opening a trade or leaving the world cancels the cast, the contest included. A second cast while one runs is refused. Cast state is not saved.

The client says when a line comes back empty: the fish got away, the contest was lost, or the cast was cancelled. A catch is said by the item gained; with a full bag the client says the fish is at the fisher's feet.

A catch goes to the bag. When the bag cannot take all its pieces, all of them drop at the fisher's feet, claimed by them like monster loot. Each catch wears the rod by one; rods are repaired like other tools.

## The contest

A fish swims up and down a column of water. Holding `GameAction.Attack` raises the net band, letting go lets it sink, and it bounces softly off the bed. While the net holds the fish the gauge fills; while it does not the gauge drains, except in the first `fishing.json:fight.graceSeconds`. A full gauge lands the fish and an empty one loses it, as does a contest longer than `fight.longestSeconds`. A contest in which the net never lost the fish is perfect: the plate of the catch says so, and the fish counts one size larger.

- **Fish differ** by `difficulty` and `temperament`: a calm one drifts, a darting one bolts, a diving one keeps low, a rising one high, a wild one hardly rests. A better rod has a larger net (`fishing.json:rods[].zone`). The easiest fish is won at the first try with the first rod; the hardest is often lost with the best.
- **One rule on both sides** (`FishFightRule`): the client plays its own input at once, so latency is not felt, and sends the steps in small batches. The server plays them again and alone decides. Steps may not run ahead of the time passed, and a player who stops sending them loses the fish (`FishFightReferee`).
- The client is told the fish's moves, the size of the net and the rates. No packet names the species, its rarity or a seed before the fish is landed, and every fish is drawn with the same figure. The moves do follow the fish's `difficulty` and `temperament`, so a changed client can guess at both and narrow down the species; this is accepted, since the bite is already spent and letting go only loses that cast.

## What one sees

- **The contest** stands beside the hero on the side away from the water: a frame of wood and brass with a reel, the water with its bed and bubbles, the fish upright and heading the way it swims, and the gauge. Two brass points on the frame mark the point of the fish the net has to hold. The net glows while it holds it and turns dull and warm while it does not. The gauge goes from red through amber to green, shimmers near the goal and pulses near empty. A key cap says what to hold, in the first seconds only. On a landing the water flashes once and throws a few drops; a lost fish shoots out of the frame. The rod bends and the line trembles with it.

| | |
| :--- | :--- |
| ![The start of a contest with its hint](../screenshots/387-a-fish-that-fights/01-start-with-hint.png) | ![The net holding a fish that swims down](../screenshots/387-a-fish-that-fights/02-covering-swimming-down.png) |
| ![The gauge near empty](../screenshots/387-a-fish-that-fights/03-losing.png) | ![The gauge near the catch](../screenshots/387-a-fish-that-fights/04-near-the-catch.png) |
| ![A perfect catch](../screenshots/387-a-fish-that-fights/05-landed-perfect.png) | ![The contest in a small window](../screenshots/387-a-fish-that-fights/06-small-window.png) |
| ![Another angler's cast](../screenshots/387-a-fish-that-fights/07-onlooker.png) | ![The instrument enlarged](../screenshots/387-a-fish-that-fights/08-instrument-enlarged.png) |

- Whatever can fish is a rod: its line shows however the art carries it. Nobody sits or sleeps with a line out.
- A rod rests on the shoulder, tip up and behind (the heldRest of its art), and never crosses the face. With a line out both hands hold it before the body and it points over the water.
- The line starts at the far end of the rod as it is drawn.
- **A cast:** the rod goes back and whips, the float flies an arc (`CastStory.FlightSeconds`) and lands in a ring with a few drops and a quiet splash.
- **Waiting:** the float bobs and the line hangs slack. Now and then, never before `NibbleSchedule.FirstSeconds`, the float twitches: a nibble. It is only a picture, drawn from the float's tile and the clock. It is no sign of the bite, it has no sound, and a player who reels on it gets nothing.
- **A bite:** the float goes under, drops and quick rings break the water, a mark stands over the float and a splash plays. The line pulls taut and trembles, the rod's tip bends to the water and a shadow circles under the float.
- **A catch:** the shadow, sized by the fish's rarity, is drawn in; the fish breaks out of the water and arcs to the angler, who holds it above their head (`CastStory.HoldSeconds`) under a plate with its name and rarity. Walking or casting again ends this at once.
- **No fish:** a lost contest snaps the line; a reel before the bite brings the line back with a bare hook; a reel too late snaps the line, the rod springs straight and the float drifts off and sinks; a cancelled cast is wound in quietly. The notices say which it was.
- Under `ReduceMotion` there is no arc, nibble, tremble or drop, and float, line, mark, shadow and held fish stand still. `ReduceFlashes` leaves out a rare catch's glints. `Low` draws the rod, line, float, mark, held fish and plate only.
- Apart from the nibble, nothing on screen says more than the server has.

## What others see

Decided by [ADR-153](../adr/ADR-153-others-see-a-cast.md). Whoever has an angler in view sees their cast drawn like their own: the throw, the float and line, the nibbles, the catch leaping and held up, the hook coming back bare, the line snapping or being wound in.

- The server sends them `AnglerSeenEvent` when the line is thrown, when the angler strikes in time and when it ends. One who arrives while a line is out is told that it lies there.
- **They are not told of the bite.** A bite is the angler's to answer within `fishing.json:reelWindowSeconds`; told to others, a second client beside them could answer it, or call it out. After the strike they see the rod bend and the water break, not the net or the gauge. A catch or a loss that follows no contest they were told of begins, for them, with a moment of the bite as it ends (`SeenCastStory.BiteSeconds`).
- The fish is named only once it is landed.
- The mark over the float, the catch's name plate, every sound and every notice are the angler's alone.
- An angler outside the view is drawn while the float of their line is in it. A name over the head moves up so as not to cover a held fish.

A rod's art lists in `shapes` what the hand holds and in `iconShapes` what only the icon shows (the coiled line and float). The code is in `desktop/Carbon.Desktop.Rendering/World/Fishing/`; `tools/screenshots/filmstrip.sh` draws fishing.png and fishing_ends.png.

## Server authority

- The contest is judged by the server alone.
- Waits, species and the fish's moves are rolled on the tick with the secret gameplay key (domain `Fishing`, [ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)).
- No packet names the species or the wait before the catch ([the contest](#the-contest) says what its moves give away).
- A cast needs the line of sight a strike needs ([ADR-144](../adr/ADR-144-what-stops-a-body-and-what-hides-a-target.md)): water never hides water, but rock, a step in height, a tree and a building do.

## Rods

`fishing.json:rods` lists the rods, worst first, each with its wait; a better rod waits less. `recipes.json` has their recipes. A better rod also lands every fish a worse rod lands. In rain or a thunderstorm an angler under the open sky waits less (`weather.json:rainFishingWaitMultiplier`, [weather](weather.md)).

## Fish

`fishing.json:fish` says what bites where: each fish has its water depth tiers, its hours, sometimes its biomes, the least rod that lands it and how often it comes among the others. The water depth tier is that of the tile under the float; the biome is the one under the fisher.

Raw fish are food that can poison and spoils into rotten food (`food.json`). `recipes.json` cooks them into grilled fish, fish stew and higher-tier dishes.

## Weight and records

Each species has a least and a greatest weight (`fishing.json:fish[].minGrams`, `maxGrams`). The server rolls the size at the strike by the rod (`rods[].sizes`) and the bait, then a weight within it (`fishing.json:size`): small, common, large or giant. Small and common fish give one piece, large two, giant three; the pieces stack like any fish. A perfect contest raises the size by one. A heavier fish fights harder, a giant much harder.

The plate of a catch names the fish, its weight, its size, "perfect" and "new record". The heaviest of each species is kept per character and shown on the fish's codex entry. While the plate shows, toasts move to the lower half of the screen and the item-gain popup stays quiet.

## Bait

A cast takes the first bait in the bag, hotbar first; a bite uses one up, a cancelled cast none, and pet bait does not go on a hook. The sign beside the float shows which is on and how many are left. `recipes.json` makes them eight at a time:

| Bait | What it does |
| :--- | :--- |
| Worm bait | The bite comes about a third sooner |
| Shrimp bait | Rare fish bite more often, a little sooner |
| Heavy bait | Heavier fish |
| Steady bait | A larger net in the contest |

Fishing without bait works as before.

## Rubbish

Now and then the line brings up an old boot, a sodden branch, a broken bottle, a rusty can or a torn net. It is most common at the shore with the first rod (about one bite in seven) and rare in the deep. It does not fight, counts for no quest, achievement, treasure map or record, and wears the rod as a fish does; like any item that reaches the bag, it is listed in the codex as seen. The workbench takes it apart into a little plain material, and villagers who buy fish buy it too, as does the angler of a [lighthouse](coast.md), for one gold a piece.

## Lands

Twelve lands have a fish of their own, which bites only there and can be caught on foot from the shore:

| Land | Fish |
| :--- | :--- |
| Beach | Reef snapper |
| Plains | Meadow carp |
| Blossom woods | Petal loach |
| Ancient forest | Mossback trout |
| Swamp | Mire catfish |
| Jungle | Canopy arowana |
| Desert | Oasis tilapia |
| Mesa | Clay sturgeon |
| Savanna | Golden mudskipper |
| Tundra | Ice smelt |
| Peaks | Snow char |
| Ashland | Ash lungfish |

Frost salmon live in tundra and peak waters, magma bream in ashland.

## Gold

Fishing must stay at or below half of monster hunting gold (ADR-083 D6, amended by [ADR-186](../adr/ADR-186-the-long-way-up.md) and [ADR-196](../adr/ADR-196-mid-and-late-game-fishing.md)), whether the fish are sold raw or cooked into dishes and sold. Each rod is checked from the bands of [`balance/gold-bands.csv`](../balance/gold-bands.csv) starting at its required level: the wood rod in every band, the iron rod from 8–19 on, the crystal rod from 20–34 on, the silverthorn rod from 35–54 on, the emberite rod from 55–74 on, and the starfall rod in 75–155. A better rod given to a new character may earn more than that until stage 8.

`FishingTableTests` takes the best mix of raw sales and recipes over any water, hour and biome, reeling the moment a fish bites, winning every contest in `fishing.json:fight.typicalSeconds` (the upper limit is checked with the shortest contest there can be), paying the station fee, with cooking and growing taking no time. Sizes, rubbish and bait, with what the bait costs, are counted. Wheat, berries and mushrooms count as free, because a player can grow or pick them.

With the current prices the best hour of cooking earns no more than the best hour of selling raw: dishes are for eating. `FishingTableTests` fails a config change that breaks the limit, and prints the best gold per hour of each rod.

Among the fish a rod is the first to land, a harder one never lists for less, and the leviathan oarfish is the dearest of all. The wood rod is the exception: the river perch lists for 3 among harder fish at 2. A trader pays nothing for a fish listed at 2, so a perch at 2 would make cooking the wood rod's fish pay more than selling them, and harder fish at 3 would put the wood rod far over half of hunting. To keep these prices, the marsh meadow stew makes two bowls and the forest river fillet three.
