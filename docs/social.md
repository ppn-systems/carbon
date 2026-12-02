# Friends and Guilds

Your friend list and your guild ("Bang hội") ([ADR-060](adr/ADR-060-friends-guilds.md)). Requests, invites and results
arrive as chat system lines ([chat](chat.md)).

## The Social panel

Press **O** (Esc closes). Two tabs:

- **Friends** — a green dot is online, grey offline. You see only whether a friend is online, never where they are.
  Click a friend: Whisper, Invite to guild (officers and the leader), Remove.
- **Guild** — `[TAG] Name` and the member count, then the members: crown = leader, chevron = officer. Click a member
  for what your rank allows: Whisper, Promote, Demote, Make leader, Kick. **Leave** (and **Disband** for the leader)
  need a second click within 3 seconds. Outside a guild the tab shows **Create** with its gold cost.

| Friends | Guild (leader, member menu open) | No guild |
| :---: | :---: | :---: |
| ![Friends tab](screenshots/social_friends.png) | ![Guild tab](screenshots/social_guild.png) | ![No guild](screenshots/social_no_guild.png) |

Captured with `tools/screenshots/capture.sh` scenarios `social_friends`, `social_guild` and `social_no_guild`
(`CARBON_UI_PREVIEW=social|social-guild|social-none` shows sample state; nothing is sent).

Other ways in: target another player and use the icons of the player target frame at the top left (Trade, Whisper,
**Add friend**, **Invite to guild**; an icon you cannot use is dimmed), or click a name in chat (Whisper, Block, Trade,
Add friend, Invite to guild).

## Commands

| Command | Does |
| :--- | :--- |
| `/friend name`, `/unfriend name` | Send a friend request (they Accept or Decline in chat), or remove a friend. |
| `/gcreate guild name TAG` | Found a guild; the last word is the tag. Costs gold (`economy.json → guild.createGold`, 10,000). |
| `/ginvite name` | Invite an online player (officers and the leader). They Accept or Decline in chat within 60 s. |
| `/gleave` | Leave your guild. The leader hands over the lead first, or disbands. |
| `/g text` | Guild chat: your guild members online. |

## Rules

| Rule | Value |
| :--- | :--- |
| Friends per character | 100 |
| Members per guild | 50 |
| Guild name | 3–20 letters, digits or spaces (Vietnamese letters allowed), unique |
| Guild tag | 2–4 letters or digits (A–Z, 0–9), unique, shown before members' names |
| Requests and invites | 5 per minute per player; an answer counts for 60 s |
| Blocked players | Their requests and invites never reach you (they are not told) |

| Rank | Invite | Kick | Promote / demote | Make leader | Disband |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Leader | ✓ | officers, members | ✓ | ✓ | ✓ |
| Officer | ✓ | members | | | |
| Member | | | | | |

Friend lists and guilds are saved (`friends`, `guilds`, `guild_members`, migration `0029_friends_guilds`).
