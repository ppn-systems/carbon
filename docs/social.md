# Friends and Guilds

Your friend list, guild ("Bang hội"), and server guild directory ([ADR-060](adr/ADR-060-friends-guilds.md), [ADR-066](adr/ADR-066-social-hub-guild-directory-and-presence-metadata.md)). Requests, invites and results arrive in the Social Hub and as chat system lines ([chat](chat.md)). The Hub's Invites tab
lists open friend, guild, party and guild war offers; each leaves the list when it is answered or expires. The server's
answer to what you do in the Hub shows beside its title, and a friend or guild invite name stays in its field until the
server accepts it.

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
| `/war TAG` | Leader or officer: challenge that guild to a [guild war](guild-war.md). |
| `/g text` | Guild chat: your guild members online. |
| `/invite name`, `/p text` | Invite to a [party](party.md), talk to it. |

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

Friend lists and guilds are saved (`friends`, `guilds`, `guild_members`, migration `0029_friends_guilds`). A save that fails stays queued and is tried again with each periodic flush and at shutdown; later saves about the same guild or character wait for it, in order, while others are written. A save that has failed for an hour is dropped with an error in the server log. Shutdown keeps trying for about 10 s and logs how many saves were not written.

Letters with items and gold, also to players who are offline, are in [mail.md](mail.md). Blocking a player also
refuses their letters.

## Guild vault and levels

One shared vault per guild ([ADR-085](adr/ADR-085-guild-vault-and-levels.md)), opened at the guild chest on the Skyhaven
square (the `guildVaultTile` of `skyhaven.json`; press **F** beside it). The window shows the level, the gold given,
the slots, your bag and the log. Every member of a guild can open it.

| Level | Gold to give (in total) | Slots |
| :---: | :---: | :---: |
| 1 | 0 | 18 |
| 2 | 10,000 | 27 |
| 3 | 35,000 | 36 |
| 4 | 95,000 | 45 |
| 5 | 245,000 | 54 |

The table lives in the server-only `economy.json → guild`; the client learns the numbers from the vault packets.

| Action | Who | Limit |
| :--- | :--- | :--- |
| Deposit an item | every member | a free slot, or a stack with room |
| Donate gold | every member | the gold is destroyed and cannot come back; refused at level 5. The window asks twice. |
| Withdraw | leader, officers | none |
| Withdraw | member | 5 stacks per UTC day, and only 24 hours after joining |

- Leaving or being kicked ends every right at once, also with the window open.
- A duel and the vault exclude each other: a fighter cannot move anything, and no duel starts while a vault operation is
  still being saved.
- While a vault operation is being saved, nothing moves between that character and a place saved apart from it: no player
  trade, chest, furnace, building, dropping or picking up, trader, bounty claim, wheel, fishing or guild founding, and a
  death takes no gold. Right after a trade the vault answers "unavailable" until both traders are saved (within seconds).
- A guild with items in its vault cannot be disbanded, and its last member cannot leave.
- The daily count is read from the log, so it survives a restart, and leaving and joining again.
- An item keeps its enhancement, durability, enchantments and affixes. **Freshness is paused in the vault**, the same
  as in a wooden chest: food neither spoils nor gets fresher there.
- The log keeps the last 100 operations. Withdrawals of the current day are kept even past 100, so that pushing lines out
  cannot reset a member's limit.

### How an operation is saved

The vault, the character and the log line change in **one database transaction**. Vault operations and membership changes
of one guild take turns. In order:

1. The server checks rank, wait time and daily count.
2. On the world tick it checks that the player is alive, at the chest and not trading, and takes from the player what is
   leaving (the deposited stack or the gold). A withdrawn stack is not in the live bag yet. From here the character is
   not saved by the periodic flush or at logout, and cannot change world.
3. It waits for any older save of that character still in flight.
4. It commits: character, vault slots, guild level and total, log line.
5. On the tick it applies the outcome, then answers. A withdrawn stack that no longer fits the bag drops at the
   player's feet.

A crash before the commit ends leaves the database as before the operation; a crash after it leaves it as after. When the
server cannot tell whether a commit happened, it asks the database until it knows, and only then answers.

Saved in `guild_vault_slots`, `guild_vault_log` and new columns of `guilds` and `guild_members` (migration
`0034_guild_vault`). A member who was already in a guild before that migration counts as having joined long ago.
