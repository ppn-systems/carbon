# Chat

Talking to other players and reading server events ([ADR-058](adr/ADR-058-chat.md)).

## The panel

The chat sits at the bottom-left of the screen, beside the hotbar. Closed, it has no box: the newest five rows stand
over the world, each on a strip of shade, and fade eight seconds after they arrive; a row stands at the height it has in
the box, so a faded row leaves a gap. One chip with a speech bubble counts the unread lines and shows the key that opens
the chat (as you bound it, **/** by default; **Enter** on the Whisper tab). Clicks there go to the world. The box, with its
tabs, scrollbar and input line, comes while you hover it or type, is only as tall as its lines, and leaves again. An offer stays on screen until it is
answered or expires.

- **Tabs**: All, World, Nearby, Whisper, Guild, System. Party lines and answers to what you did (a command, a request,
  a refusal) show on every tab. A tab shows a count of lines you have not seen. Clicking
  World, Nearby or Guild also makes it the channel you type on.
- **Scroll** the history with the mouse wheel over the panel (the last 200 lines are kept).
- **Click a name** for a menu: Whisper, Block, Trade, Add friend, Invite to party, Invite to guild for guild officers and the leader
  ([friends and guilds](social.md)), and Report, which fills in `/report name ` and leaves the reason to type.
- **Offers** (trade requests, duel and war challenges, friend, guild and party invites) show **Accept** and **Decline**
  under the line until they are answered or expire. A `!` on the **All** tab stays while one is open. Friend, guild,
  party and war offers are also listed in the [Social Hub](social.md)'s Invites tab.

Typing on World (the diamond fee, red when the balance cannot pay), before and after:

![Chat panel, typing](screenshots/hud-bars/chat_active_en.jpg)

Closed, with fresh lines: [English](screenshots/hud-bars/chat_quiet_en.jpg). Vietnamese:
[typing](screenshots/hud-bars/chat_active_vi.jpg).

Captured with `tools/screenshots/capture.sh` scenarios `chat_active`, `chat_quiet` and `chat_idle`
(`CARBON_UI_PREVIEW=chat|chat-quiet|chat-idle` shows sample lines; nothing is sent).

## Typing

**/** opens the input line, **Enter** sends, **Esc** cancels. On the **Whisper** tab **Enter** also opens it, aimed at
the last player who whispered you, or the last one you whispered if that is newer. The target does not change while you
type, and a line typed on that tab is only sent as a whisper unless a command names another channel; with nobody to
answer it stays in the input line. While you type, movement and hotkeys are off. Clicking another tab while a whisper is typed shows that tab and keeps the line a whisper; picking another player or opening guild chat drops it, and the up key recalls a whisper as `/w name text`.
Vietnamese works with any input method (Telex/VNI via the system IME): letters typed with separate tone marks are
combined into the precomposed letter.

| Command | Does |
| :--- | :--- |
| `/w name text` | Whisper `text` to `name`. `/w name` alone switches the input line to whisper that player. |
| `/r text` | Reply to the last whisper. `/r` alone switches the input line to that player. |
| `/n text` | Nearby: players around you (about 20 tiles). |
| `/world text` | World: every player online. Costs **1 diamond** per line (shown next to the input). At most one line every 5 seconds. |
| `/g text` | Guild: your guild members online ([friends and guilds](social.md)). |
| `/friend name`, `/unfriend name` | Send a friend request, or remove a friend. |
| `/gcreate guild name TAG`, `/ginvite name`, `/gleave` | Found a guild (the last word is the tag), invite a player, leave your guild. |
| `/report name reason` | Tell the moderators about a player ([below](#reporting-a-player)). |
| `/block name`, `/unblock name` | Stop or allow that player's lines reaching you. Saved with your character. |

A command without text switches the channel and keeps the input line open; plain text goes to the current channel.

## Rules (server)

- A line is at most **160** characters. Line breaks, control characters and invisible characters are removed.
- At most **5 lines per 10 seconds** on all channels, and **1 per 5 seconds** on World. Lines over the limit are not
  sent. Going over the limit three times within 30 seconds mutes you: 30 s, then 2 min, 10 min and 1 h for repeat
  offences. The steps start over after an hour without a mute.
- A World line costs diamonds (`worldFeeDiamonds`, default 1), charged only when the line is actually sent: a line
  refused for any other reason costs nothing. Without enough diamonds the line is not sent, it stays in the input
  line and the diamond badge flashes red. Nearby, Whisper and Guild are free.
- Words on the server's list are masked with `*`.
- A whisper to a player who is not online tells you so. A player who blocked you does not get your lines.

All limits and the word list are in the server-only `resources/config/chat.json`.

## Reporting a player

`/report name reason` takes a reason of up to **200** characters, **3** times in **10 minutes** for each account. The
player reported must be online or gone for less than 10 minutes, and cannot be yourself.

**The server keeps the last 10 chat lines of each online player in memory**, with the UTC time and the channel, and
**writes them to its log when somebody reports that player**. A whisper is written only when the person reporting is
the one who received it. Lines are kept as typed, before masking, and are never stored in the database. They are dropped
once the player has been gone for 10 minutes (the next time somebody joins, leaves, talks or reports).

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
uint id = notices.Offer(connectionId, SystemNoticeKind.TradeInvite, TimeSpan.FromSeconds(30), accepted => { /* ... */ }, "Ann");
```

`Offer` calls back once, on a network thread, only for the offered player and only within the lifetime. The client
closes the buttons at the age `OfferLifetimes` gives the kind, so keep that value equal to the server's. Add a new
`SystemNoticeKind` (append-only) together with its `chat.notice.*` text in `en.ini` and `vi.ini` and a case in
`ChatLineFormatter.FormatNotice`.
