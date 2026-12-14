# Friends and Guilds

Your friend list, guild ("Bang hội"), and server guild directory ([ADR-060](adr/ADR-060-friends-guilds.md), [ADR-066](adr/ADR-066-social-hub-guild-directory-and-presence-metadata.md)). Requests, invites and results arrive in the Social Hub and as chat system lines ([chat](chat.md)).

## The Social & Guild Hub (`[O]`)

Press **O** (Esc closes):

- **Friends** — online status, current world/zone presence metadata, and quick actions (Whisper, Invite to guild, Remove).
- **Guild** — `[TAG] Name`, guild notice/announcement, member roster & ranks (crown = leader, chevron = officer), and rank-gated actions (Whisper, Promote, Demote, Make leader, Kick; **Leave** / **Disband** require a second confirmation click within 3 s).
- **Guild Directory & Creation** — outside a guild, browse recruiting guilds on the server (`GuildDirectoryRequest` / `GuildDirectorySync`, `0x5000–0x50FF` Social band) or **Create** a new guild (`10,000` gold).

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
