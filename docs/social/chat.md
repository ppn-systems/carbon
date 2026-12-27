# Chat

Talking to other players and reading server events ([ADR-058](../adr/ADR-058-chat.md)).

## The panel

The chat sits at the bottom-left of the screen, beside the hotbar. Closed, it has no box: the newest rows
(`ChatQuietLines.MaxRows` of them) stand over the world, each on a strip of shade, and fade
`ChatBox.IdleFadeSeconds` after they arrive; a row stands at the height it has in
the box, so a faded row leaves a gap. One chip with a speech bubble counts the unread lines and shows the key that opens
the chat (`GameAction.Chat` as you bound it; **Enter** on the Whisper tab). Clicks there go to the world. The box, with its
tabs, scrollbar and input line, comes while you hover it or type, is only as tall as its lines, and leaves again. An offer stays on screen until it is
answered or expires.

- **Tabs**: All, World, Nearby, Whisper, Guild, System. Party lines and answers to what you did (a command, a request,
  a refusal) show on every tab. A tab shows a count of lines you have not seen. Clicking
  World, Nearby or Guild also makes it the channel you type on.
- **Scroll** the history with the mouse wheel over the panel (only the newest `ChatLog.DefaultCapacity` lines are kept).
- **Click a name** for a menu: Whisper, Block, Trade, Add friend, Invite to party, Invite to guild for guild officers and the leader
  ([friends and guilds](social.md)), and Report, which fills in `/report name ` and leaves the reason to type.
- **Offers** (trade requests, duel and war challenges, friend, guild and party invites) show **Accept** and **Decline**
  under the line until they are answered or expire. A `!` on the **All** tab stays while one is open. Friend, guild,
  party and war offers are also listed in the [Social Hub](social.md)'s Invites tab.

## Typing

`GameAction.Chat` opens the input line, **Enter** sends, **Esc** cancels. On the **Whisper** tab **Enter** also opens it, aimed at
the last player who whispered you, or the last one you whispered if that is newer. The target does not change while you
type, and a line typed on that tab is only sent as a whisper unless a command names another channel; with nobody to
answer it stays in the input line. While you type, movement and hotkeys are off. Clicking another tab while a whisper is typed shows that tab and keeps the line a whisper; picking another player or opening guild chat drops it, and the up key recalls a whisper as `/w name text`.
Vietnamese works with any input method (Telex/VNI via the system IME): letters typed with separate tone marks are
combined into the precomposed letter.

| Command | Does |
| :--- | :--- |
| `/w name text` | Whisper `text` to `name`. `/w name` alone switches the input line to whisper that player. |
| `/r text` | Reply to the last whisper. `/r` alone switches the input line to that player. |
| `/n text` | Nearby: players around you (`chat.json:nearbyRadius`, in world units). |
| `/world text` | World: every player online. Each line costs diamonds (the price is shown next to the input) and World has its own, tighter rate limit ([below](#rules-server)). |
| `/g text` | Guild: your guild members online ([friends and guilds](social.md)). |
| `/friend name`, `/unfriend name` | Send a friend request, or remove a friend. |
| `/gcreate guild name TAG`, `/ginvite name`, `/gleave` | Found a guild (the last word is the tag), invite a player, leave your guild. |
| `/report name reason` | Tell the moderators about a player ([below](#reporting-a-player)). |
| `/block name`, `/unblock name` | Stop or allow that player's lines reaching you. Saved with your character. |

A command without text switches the channel and keeps the input line open; plain text goes to the current channel.

## Rules (server)

- A line is at most `chat.json:maxTextLength` characters. Line breaks, control characters and invisible characters are removed.
- There is a limit on lines for all channels together (`chat.json:allChannels`) and a tighter one for World
  (`chat.json:world`). Lines over the limit are not sent. Going over the limit again and again in a short time
  (`chat.json:violationsBeforeMute`, `violationWindowSeconds`) mutes you. A repeat offence mutes longer
  (`chat.json:muteStepsSeconds`), and the steps start over after a time without a mute (`muteResetSeconds`).
- A World line costs diamonds (`chat.json:worldFeeDiamonds`), charged only when the line is actually sent: a line
  refused for any other reason costs nothing. Without enough diamonds the line is not sent, it stays in the input
  line and the diamond badge flashes red. Nearby, Whisper and Guild are free.
- Words on the server's list are masked with `*`.
- A whisper to a player who is not online tells you so. A player who blocked you does not get your lines.

All limits and the word list are in the server-only `resources/config/chat.json`.

## Reporting a player

`/report name reason` takes a reason of up to `ReportCommands.MaxReasonLength` characters. Each account can report
only a few times in a while (`ReportQuota.MaxReports` in `ReportQuota.Window`). The player reported must be online or
gone for less than `ChatEvidenceLog.Retention`, and cannot be yourself.

**The server keeps the newest chat lines of each online player in memory** (`RecentChatLines.Capacity`), with the UTC time and the channel, and
**writes them to its log when somebody reports that player**. A whisper is written only when the person reporting is
the one who received it. Lines are kept as typed, before masking, and are never stored in the database. They are dropped
once the player has been gone for `ChatEvidenceLog.Retention` (the next time somebody joins, leaves, talks or reports).

A report is one warning line in the server log, `[Report]`, with both names, both account ids, the reason and the
lines; control characters are written as `\uXXXX`. Players online who may `/mute` get one line with the two names and
the reason. You get a confirmation; the reported player gets nothing.

## System lines

The server sends system lines as a kind plus arguments; your client shows them in your language:
level ups, a boss appearing near you, server announcements, chat refusals (muted, too fast, player not found), and
offers from other features.

## For developers

Other server features talk to the player through `ISystemNoticeService` (implemented by `SystemNotices`; `ChatParts` builds the parts of chat):

```csharp
notices.Notify(connectionId, SystemNoticeKind.Blocked, "Ann");
notices.Announce("Server restarts in 5 minutes");
uint id = notices.Offer(connectionId, SystemNoticeKind.TradeInvite, TimeSpan.FromSeconds(OfferLifetimes.TradeSeconds), accepted => { /* ... */ }, "Ann");
```

`Offer` calls back once, on a network thread, only for the offered player and only within the lifetime. The client
closes the buttons at the age `OfferLifetimes` gives the kind, so keep that value equal to the server's. Add a new
`SystemNoticeKind` (append-only) together with its `chat.notice.*` text in `en.ini` and `vi.ini` and a case in
`ChatLineFormatter.FormatNotice`.
