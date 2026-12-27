# Friends and Guilds

Your friend list, guild ("Bang hội"), and server guild directory ([ADR-060](../adr/ADR-060-friends-guilds.md), [ADR-066](../adr/ADR-066-social-hub-guild-directory-and-presence-metadata.md)). Requests, invites and results arrive in the Social Hub and as chat system lines ([chat](chat.md)). The Hub's Invites tab
lists open friend, guild, party and guild war offers; each leaves the list when it is answered or expires. The server's
answer to what you do in the Hub shows beside its title, and a friend or guild invite name stays in its field until the
server accepts it.

## The Social & Guild Hub

`GameAction.Social` opens it (Esc closes):

- **Friends** — online status, current world/zone presence metadata, and quick actions (Whisper, Invite to guild, Remove).
- **Guild** — the guild's crest, `[TAG] Name`, rank, power and members; the roster with ranks (crown = leader, chevron = officer); the notice; the chosen member with the actions one's rank allows (Whisper, Invite to party, Promote, Demote, Transfer lead, Kick). **Leave** / **Disband** ask first ([the page](../art/hud-ui.md#the-guild-page)).
- **Invites** — the open offers, to accept or decline.
- **Blocked** — the players you blocked, each with one click to unblock.
- **Guild Directory & Creation** — outside a guild, browse recruiting guilds on the server (`GuildDirectoryRequest` / `GuildDirectorySync`, `0x7000–0x7FFF` Social band) or **Create** a new guild (it costs gold, `economy.json:guild.createGold`).

| Friends | Guild (leader, member menu open) | No guild |
| :---: | :---: | :---: |
| ![Friends tab](../screenshots/social/friends.png) | ![Guild tab](../screenshots/social/guild-en.png) | ![No guild](../screenshots/social/guild-empty.png) |

Captured with `tools/screenshots/capture.sh` scenarios `social_friends`, `social_guild` and `social_no_guild`
(`CARBON_UI_PREVIEW=social|social-guild|social-none` shows sample state; nothing is sent).

Other ways in: target another player and use the icons of the player target frame at the top left (Trade, Whisper,
**Add friend**, **Invite to guild**, **Duel**, **Party invite**; an icon you cannot use is dimmed), or click a name in
chat (Whisper, Block, Trade, Add friend, Invite to party, Invite to guild).

## Commands

| Command | Does |
| :--- | :--- |
| `/friend name`, `/unfriend name` | Send a friend request (they Accept or Decline in chat), or remove a friend. |
| `/gcreate guild name TAG` | Found a guild; the last word is the tag. Costs gold (`economy.json:guild.createGold`). |
| `/ginvite name` | Invite an online player (officers and the leader). They Accept or Decline in chat within `OfferLifetimes.InvitationSeconds`. |
| `/gleave` | Leave your guild. The leader hands over the lead first, or disbands. |
| `/war TAG` | Leader or officer: challenge that guild to a [guild war](guild-war.md). |
| `/g text` | Guild chat: your guild members online. |
| `/invite name`, `/p text` | Invite to a [party](party.md), talk to it. |

## Rules

| Rule | Value |
| :--- | :--- |
| Friends per character | at most `SocialLimits.MaxFriends` |
| Members per guild | at most `SocialLimits.MaxGuildMembers` |
| Guild name | letters, digits or spaces (Vietnamese letters allowed), unique; length from `SocialLimits.MinGuildNameLength` to `SocialLimits.MaxGuildNameLength` |
| Guild tag | letters or digits (A–Z, 0–9), unique, shown before members' names; length from `SocialLimits.MinGuildTagLength` to `SocialLimits.MaxGuildTagLength` |
| Requests and invites | limited per player (`SocialRules.MaxRequests` in `SocialRules.RequestWindowSeconds`); an answer counts for `OfferLifetimes.InvitationSeconds` |
| Blocked players | Their requests and invites never reach you (they are not told) |

| Rank | Invite | Kick | Promote / demote | Make leader | Disband |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Leader | ✓ | officers, members | ✓ | ✓ | ✓ |
| Officer | ✓ | members | | | |
| Member | | | | | |

Friend lists and guilds are saved (`friends`, `guilds`, `guild_members`). A save that fails stays queued and is tried again with each periodic flush and at shutdown; later saves about the same guild or character wait for it, in order, while others are written. A save that has failed for `SocialSaveQueue.GiveUpAfter` is dropped with an error in the server log. Shutdown keeps trying for `StopShares.SocialSaves` and logs how many saves were not written.

Letters with items and gold, also to players who are offline, are in [mail.md](mail.md). Blocking a player also
refuses their letters.

## Guild vault and levels

One shared vault per guild ([ADR-085](../adr/ADR-085-guild-vault-and-levels.md)), opened at the guild chest on the Skyhaven
square (`skyhaven.json:guildVaultTile`; `GameAction.Interact` beside it). The window shows the level, the gold given,
the slots, your bag and the log. Every member of a guild can open it.

The levels are in the server-only `economy.json:guild.vaultLevels`: each row is the gold to add to reach that level and
the slots it gives. The client learns the numbers from the vault packets.

| Action | Who | Limit |
| :--- | :--- | :--- |
| Deposit an item | every member | a free slot, or a stack with room |
| Donate gold | every member | the gold is destroyed and cannot come back; refused at the last level. The window asks twice. |
| Withdraw | leader, officers | none |
| Withdraw | member | a few stacks per UTC day (`economy.json:guild.memberWithdrawalsPerDay`), and only some time after joining (`economy.json:guild.memberWithdrawWaitHours`) |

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
- The log keeps the newest `SocialLimits.GuildVaultLogLines` operations. Withdrawals of the current day are kept even past that, so that pushing lines out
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

Saved in `guild_vault_slots`, `guild_vault_log` and columns of `guilds` and `guild_members`.
