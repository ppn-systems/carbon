# Parties

A few players (at most `PartyRewardSplit.MaxMembers`) who fight and share together ([ADR-101](../adr/ADR-101-party.md)). A party has one leader, lives
only in the server's memory (a restart ends it) and reaches across worlds.

## Forming and leaving

- Invite by name: `/invite name`, **Invite to party** in a chat name's menu, the party icon on the target frame, or the invite button on an online friend or
  guild member in the [Social Hub](social.md). The other player answers **Accept** or **Decline** on the chat line,
  or in the Social Hub's Invites tab,
  within `OfferLifetimes.InvitationSeconds`.
- Players who blocked each other cannot invite each other, and a player already in a party cannot be invited.
- A refused request says why. A block and a party elsewhere read the same, so a block is not revealed.
- The party frame's **Leave**, **Promote** and **Remove** buttons ask once: a second click within `PartyInteraction.ConfirmWindow` acts. A double click only asks.
- The leader invites, removes, hands over the lead and disbands. When the leader leaves, the member who joined first
  takes over.
- A member who disconnects keeps the seat for `PartyRules.SeatHoldSeconds` and is back in the party on return.

| Command | Does |
| :--- | :--- |
| `/invite name` | Invite an online player (starts a party when you are in none). |
| `/pkick name`, `/plead name`, `/pdisband` | Leader: remove a member, hand over the lead, end the party. |
| `/pleave` | Leave the party. |
| `/p text` | Talk to the party, wherever its members are. |

## What is shared

A member is **near** when in the same world, alive and less than `PartyRules.ShareRangeTiles` tiles from the monster when it dies.
`n` is the number of near members. The player who lands the hit is no exception: a killer who is dead or too far (an
effect can outlive or outrange its caster) gets no share, and the others share as if the killer were not there. When no
member is near, the killer is rewarded as a lone player.

| Reward | Rule |
| :--- | :--- |
| Power (SM) and Potential (TN), per hit and per kill | The pool is raised by `1 + 0.1 × (n − 1)` and divided evenly. Each member then applies their own stage difference; a monster counts as at most `PartyRewardSplit.MaxLevelsAbove` stages above a member. Fractions are carried to the next hit, so the members together never get more than the raised pool. |
| Gold | Split when picked up among the members near the pile; the remainder goes to the player who picked it up (ledger reason `PartyShare`). |
| Items | Each drop is given to the next near member in turn and held for them for `economy.json:groundLoot.ownerProtectionSeconds`. Drop rates do not change. |
| Bounties, the monster codex, quests and achievements | The kill counts for every near member. |
| Diamonds and diamond pity | Unchanged: the player who killed. |

A player with no party, or with nobody near, gets exactly what they would get alone.

## On screen

The frame on the left lists each member with health, mana, realm, distance or world, and whether they are dead or
offline; the leader has two extra buttons per member. Members show on the minimap and the world map. The server sends
a member's numbers at most twice a second, only when they changed and only to the party.

| Invite | In a fight | World map |
| :---: | :---: | :---: |
| ![Party invite](../screenshots/social/party-invite.png) | ![Party frame in a fight](../screenshots/social/party-fight.png) | ![Member on the map](../screenshots/social/party-map.png) |

Captured with `tools/screenshots/capture.sh --lang vi <dir> '^party_'`: two real clients against a local server.

## Pings

A member points at a tile for the party ([ADR-122](../adr/ADR-122-way-finding-death-loot-and-party-pings.md)):

| Click | Ping | Mark |
| :--- | :--- | :--- |
| Middle click on the minimap or the World Map, or hold `GameAction.Ping` and click in the world | Go here | Ring |
| The same with Shift | Danger | Triangle |
| The same with Ctrl | Loot | Square |

The party members in the sender's world see it for `SocialLimits.PartyPingShownSeconds`, with the sender's name, on both maps and as an arrow
at the screen edge with the distance, and hear the notification sound. A new ping replaces the sender's last one.
The server relays only `SocialLimits.PartyPingsPerWindow` pings of a member in `SocialLimits.PartyPingWindowSeconds` and drops the rest without a word. A member who blocked
the sender does not see them.

## Packets

`InviteToParty` (`0x7084`), `LeaveParty` (`0x7086`), `KickPartyMember` (`0x7088`), `PromotePartyMember` (`0x708A`) and `DisbandParty` (`0x708C`), client to server, `PartyChangedEvent` (`0x7880`, the roster), `PartyVitalsChangedEvent` (`0x7881`, one
member's numbers), `PingParty` (`0x7082`, client to server) and `PartyPingedEvent` (`0x7882`). The rules above live in
`PartyRules`, `PartyRewardSplit`, `Party` and `PartyBook`, with `PartyService` taking the requests and `PartyPings` the pings; the limits of pings are in `SocialLimits`.
