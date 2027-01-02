# Achievements and titles

Achievements in groups (combat, exploration, crafting, life, social, challenge, underworld), and titles ([ADR-108](../adr/ADR-108-achievements-and-titles.md), [ADR-120](../adr/ADR-120-lasting-rift-rewards.md)). The list, goals, titles and which ones are rare are in [`resources/config/achievements.json`](../../resources/config/achievements.json). Achievements give no gold or stats. Two belong to the story ([quests](quests.md), [ADR-223](../adr/ADR-223-a-story-with-a-reason.md) D6): an answer in its last quest earns one of them with its title, and the list shows neither until it is earned.

## Playing

- The codex (`GameAction.Codex`) has an **Achievements** tab: how many are earned per group, progress of each one, and the button that shows a title beside your name. A title can only be chosen once its achievement is earned.
- The title replaces the realm line above the character and shows on the target panel, the character sheet and the friends list. A name too long to share its line moves the title under it on the target panel, and is the part cut on the character sheet. The "show realm titles" setting of the viewer hides it above the character and on the target panel.
- Earning one shows a banner that takes no input, and a chat line. A rare one is also told to the guild.

## Counting

- The server counts where the event succeeds: kills, codex discoveries, power stage, tower floor, rift tiers cleared for the first time, scheduled world boss wins, treasure, crafting, finished construction jobs, enhancement, socketing, fishing, harvesting, bounty claims, friends, guild membership, the way down a shaft and the regions of the land below, trades, guild war wins, duels, base defences and the answer that ends the story.
- Creative Mode counts nothing.
- A character made before achievements is filled in once from what was already stored (codex kills, bosses, species, biomes and items, highest tower floor), plus its power stage, friends and guild, without banners. Guild war wins are not filled in, because stored results do not name the fighters.
- Progress is kept in memory for all worlds and written with the periodic flush to `character_achievements`, so it survives leaving before a save.

## Code

| Part | Where |
| :--- | :--- |
| Catalog | `engine/Carbon.Progression/Achievements/` |
| Counting, titles, saving | `server/Carbon.Application/Achievements/` |
| World hook (`OnAchievementDeedLocked`) | `server/Carbon.Application/World/Deeds/AchievementRecorder.cs` |
| Packets | `ListAchievements`, `SelectTitle`, `AchievementsChangedEvent`, `PlayerTitlesChangedEvent` in `contracts/Carbon.Contracts.Adventures/Achievements/` |
| Client | `app/Carbon.App.Hud/Codex/CodexAchievementsPage.cs`, `app/Carbon.App.Hud/Banners/AchievementBannerWidget.cs` |
