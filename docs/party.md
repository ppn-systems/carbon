# Parties

Up to five players who fight and share together ([ADR-101](adr/ADR-101-party.md)). A party has one leader, lives
only in the server's memory (a restart ends it) and reaches across worlds.

## Forming and leaving

- Invite by name: `/invite name`, **Invite to party** in a chat name's menu, the party icon on the target frame, or the invite button on an online friend or
  guild member in the [Social Hub](social.md). The other player answers **Accept** or **Decline** on the chat line,
  or in the Social Hub's Invites tab,
  within 60 seconds.
- Players who blocked each other cannot invite each other, and a player already in a party cannot be invited.
- A refused request says why. A block and a party elsewhere read the same, so a block is not revealed.
- The party frame's **Leave**, **Promote** and **Remove** buttons ask once: a second click within 3 seconds acts. A double click only asks.
- The leader invites, removes, hands over the lead and disbands. When the leader leaves, the member who joined first
  takes over.
- A member who disconnects keeps the seat for 5 minutes and is back in the party on return.

| Command | Does |
| :--- | :--- |
| `/invite name` | Invite an online player (starts a party when you are in none). |
| `/pkick name`, `/plead name`, `/pdisband` | Leader: remove a member, hand over the lead, end the party. |
| `/pleave` | Leave the party. |
| `/p text` | Talk to the party, wherever its members are. |

## What is shared

A member is **near** when in the same world, alive and less than 40 tiles from the monster when it dies.
`n` is the number of near members. The player who lands the hit is no exception: a killer who is dead or too far (an
effect can outlive or outrange its caster) gets no share, and the others share as if the killer were not there. When no
member is near, the killer is rewarded as a lone player.

| Reward | Rule |
| :--- | :--- |
| Power (SM) and Potential (TN), per hit and per kill | The pool is raised by `1 + 0.1 × (n − 1)` and divided evenly. Each member then applies their own stage difference; a monster counts as at most 10 stages above a member. Fractions are carried to the next hit, so the members together never get more than the raised pool. |
| Gold | Split when picked up among the members near the pile; the remainder goes to the player who picked it up (ledger reason `PartyShare`). |
| Items | Each drop is given to the next near member in turn and held for them for 60 seconds. Drop rates do not change. |
| Bounties and the monster codex | The kill counts for every near member. |
| Diamonds and diamond pity | Unchanged: the player who killed. |

A player with no party, or with nobody near, gets exactly what they would get alone.

## On screen

The frame on the left lists each member with health, mana, realm, distance or world, and whether they are dead or
offline; the leader has two extra buttons per member. Members show on the minimap and the world map. The server sends
a member's numbers at most twice a second, only when they changed and only to the party.

| Invite | In a fight | World map |
| :---: | :---: | :---: |
| ![Party invite](screenshots/party_invite.png) | ![Party frame in a fight](screenshots/party_fight.png) | ![Member on the map](screenshots/party_map.png) |

Captured with `tools/screenshots/capture.sh --lang vi <dir> '^party_'`: two real clients against a local server.

## Packets

`PartyCommand` (`0x500A`, client to server), `PartyStatus` (`0x5020`, the roster) and `PartyVitals` (`0x5021`, one
member's numbers). The rules above live in `PartyRules` and `PartyRewardSplit`.
