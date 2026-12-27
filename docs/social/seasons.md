# Seasonal events

Seasonal events follow the Vietnamese calendar ([ADR-109](../adr/ADR-109-seasonal-events.md)): Lunar New Year (Tết), Hung Kings Commemoration, Mid-Autumn, Halloween and Christmas.

## Calendar

[`seasons.json`](../../resources/config/seasons.json) is server-only. It writes out each event's first and last day, year by year, as Vietnam days (`SeasonCalendar.VietnamOffset`); an event starts at 00:00 on its first day and ends at 24:00 on its last. The server refuses to start when two events overlap, and a test fails when less than a year of dates remains: add the next years then.

The server's clock decides what runs. The client is told with `SeasonChangedEvent` and never works it out.

## While an event runs

- **Skyhaven** hangs the event's decorations and the festival keeper stands there. The decorations are drawn by the client; the map is never changed.
- One monster species wears festival clothes.
- Players see one chat line when they enter and one when the event ends.
- A kill of a monster no more than `seasons.json:tokenLevelGap` stages below the player may also drop the event's token, at `seasons.json:tokenDropChance`, rolled from the server's secret key.

## Festival shop

The keeper trades tokens for decorations, festival food and fireworks; with Shift held one click asks for several (`FestivalWindow.BulkBuy`). Each of
the goods is a row with its item card under the pointer. Goods and prices are in [`festival.json`](../../resources/config/festival.json). Nothing there is sold to NPCs or is stronger than its ordinary counterpart. `Carbon.BalanceSim` checks that one of everything takes a reasonable number of hours of hunting (`SeasonShopModel`).

Tokens and goods stay after the event: tokens buy again next year, decorations can still be placed, food eaten and fireworks lit.

## Fireworks

A firework is used up when lit, is only for the eyes and is seen by nearby players. Each player waits `festival.json:fireworkCooldownSeconds` between two. It can be lit in towns, where every attack stays refused.

## Administrator switch

`/season <tet|hung_kings|mid_autumn|halloween|christmas|off|auto>` needs the weather permission. The switch is held in memory: after a restart the server follows the calendar again.

## Wire

| Packet | Direction | Opcode |
| :--- | :--- | :--- |
| `SeasonChangedEvent` (event, end time) | server to client | `0x38E2` |
| `ExchangeSeasonTokens` (keeper, item, quantity) | client to server | `0x60C0` |
