# Weather

The weather of the Overworld changes by itself and matters. Decided by [ADR-091](../adr/ADR-091-weather-with-gameplay-effect.md). Numbers live in `resources/config/weather.json`, which the server never sends to clients.

## Schedule

- Every `periodSeconds` of real time (10 minutes) the server picks the weather: clear 65 %, rain 25 %, thunderstorm 10 %.
- A thunderstorm never follows a thunderstorm.
- Skyhaven and caverns are always clear.
- The pick uses the secret gameplay key (domain `Weather`, [ADR-026](../adr/ADR-026-server-secret-gameplay-entropy.md)) and the period number, so a restarted server gives the same period the same weather and no client can tell the next one.
- `/weather` wins until the period ends. From the server console it acts on the Overworld.

## Outdoors

A tile is outdoors when it has no roof, by the room system. A village square is outdoors; a house is not.

## Rain and thunderstorms

Both, outdoors only:

- the wait for a bite is 20 % shorter, judged where the angler stands at the cast ([fishing](fishing.md));
- burning goes out, on players and monsters;
- monsters notice a target from 15 % closer. A chase already running and the leash do not change.

Over frozen tundra and alpine peaks the client draws the rain as snow. That is only a picture: the rules above are those of rain.

## Lightning

A strike that lands lights the view for a moment and shakes the camera when it is near; `Reduce Flashes` and `Screen Shake` apply ([graphics quality](../art/graphics-quality.md)).

In a thunderstorm each player outdoors has on average one strike near them every 45 seconds.

1. A ring shows on the ground for 1.5 seconds. Only players who can see the spot are told.
2. The strike takes 15 % of maximum health from every player and monster in the ring (radius 1.5 tiles) and outdoors.

Lightning leaves a player at 1 HP at least, never damages a structure, never aims at or hurts a player in a [duel](../social/duels.md), never strikes a village, and a monster it kills gives no reward. A strike that hurts a sailor wears the [boat](boats.md) like any hit.

## Network

The weather travels in `WorldEnvironmentChangedEvent`. A strike is one `LightningWarningEvent` push (spot and strike tick); its damage arrives as ordinary combat hits.
