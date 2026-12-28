# Weather

The weather of the Overworld changes by itself and matters. Decided by [ADR-091](../adr/ADR-091-weather-with-gameplay-effect.md). Numbers live in `resources/config/weather.json`, which the server never sends to clients.

## Schedule

- Every `weather.json:periodSeconds` of real time the server picks the weather: clear, rain or thunderstorm, by the chances `weather.json:clearPercent`, `weather.json:rainPercent` and `weather.json:thunderPercent`.
- A thunderstorm never follows a thunderstorm.
- Skyhaven and caverns are always clear.
- The pick uses the secret gameplay key (domain `Weather`, [ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)) and the period number, so a restarted server gives the same period the same weather and no client can tell the next one.
- A world that is left and started again keeps the weather it had for the time that was left of it, then follows the timetable ([ADR-200](../adr/ADR-200-the-world-keeps-its-hour.md)). Crops count the rain of the timetable throughout.
- `/weather` wins until the period ends. From the server console it acts on the Overworld.

## Outdoors

A tile is outdoors when it has no roof, by the room system. A village square is outdoors; a house is not.

## Rain and thunderstorms

Both, outdoors only:

- the wait for a bite is shorter (`weather.json:rainFishingWaitMultiplier`), judged where the angler stands at the cast ([fishing](fishing.md));
- burning goes out, on players and monsters;
- monsters notice a target only from closer (`weather.json:rainMonsterDetectionMultiplier`). A chase already running and the leash do not change.

Over frozen tundra and alpine peaks the client draws the rain as snow. That is only a picture: the rules above are those of rain.

## Lightning

A strike that lands lights the view for a moment and shakes the camera when it is near; `Reduce Flashes` and `Screen Shake` apply ([graphics quality](../art/graphics-quality.md)).

In a thunderstorm each player outdoors has on average one strike near them every `weather.json:lightningMeanSeconds`.

1. A ring shows on the ground for `LightningWarningEvent.WarningSeconds`. Only players who can see the spot are told.
2. The strike takes `weather.json:lightningDamageFraction` of maximum health from every player and monster that is outdoors and in the ring (`LightningWarningEvent.RadiusTiles`).

Lightning leaves a player at 1 HP at least, never damages a structure, never aims at or hurts a player in a [duel](../social/duels.md) or a [guild war](../social/guild-war.md), does not hurt a protected player or the [scheduled world boss](../gameplay/world-boss.md), never strikes a village, and a monster it kills gives no reward. A strike that hurts a player counts as a hit: it wears a [boat](boats.md) and throws a rider off a [mount](mounts.md).

## Network

The weather travels in `WorldEnvironmentChangedEvent`. A strike is one `LightningWarningEvent` push (spot and strike tick); its damage arrives as ordinary combat hits.
