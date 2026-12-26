# 283 — One way to write a number

> **Type:** fix
> **Scope:** desktop, resources
> **Depends on:** 227, 234, 238, 239, 240, 257, 270 (they edit the language files), 264 (it edits most windows that write a number), 281 (it decides the number in a skill cell), 284 (it edits the language files and the map painters)
> **ADR:** ADR-141 (new: how the client writes a number; it amends the sentence "invariant culture" of ADR-023 D2)
> **Declared paths:**
> - `resources/localization/en.ini`, `resources/localization/vi.ini`, `resources/localization/locales.ini`, `resources/localization/README.md`
> - `desktop/Carbon.Desktop.Abstractions/Localization/**`, `desktop/Carbon.Desktop.Abstractions/Formatting/**`
> - `desktop/Carbon.Desktop.Hud/**`, `desktop/Carbon.Desktop.Rendering/{Feedback,Overlays,World/Structures}/**`, `desktop/Carbon.Desktop.Ui/Controls/{MoneyText,UiPager}.cs` (only where a number is written)
> - `desktop/Carbon.Desktop.Networking/Player/**`, `desktop/Carbon.Desktop.Abstractions/World/ItemUseRules.cs`, `desktop/Carbon.Desktop.Abstractions/StatusEffects/StatusLevelLabels.cs` (callers)
> - `tests/desktop/**`, `tests/architecture/**`
> - `docs/adr/ADR-141-*.md`, `docs/adr/ADR-023-*.md` (the pointer to ADR-141 only)

## Context

The Vietnamese client writes numbers the English way and in several dialects. `TextArg` writes with the invariant culture and no grouping. `MoneyText`, `PowerNumberFormatter.FormatExact`, the guild, trade and lucky wheel windows write `N0` with a comma: `3,160`, `210,309 SM`. In Vietnamese the comma is the decimal mark, and `settings.ui_scale.x1_25` already reads `1,25×`. About 70 places format a number by themselves; `HotbarWidget` takes the machine's culture.

One rule stands three times with two results: `PowerNumber` (player frame) cuts, `PowerNumberFormatter.FormatCompact` and `VitalsClusterWidget.WriteCompactNumber` round. Power 1,999,999 reads `1.9M` in the frame and `2M` elsewhere, and a requirement `2M` then looks met when it is not.

Two owners write durations: `DurationTextFormatter` (localized) and `PowerNumberFormatter.FormatDuration` (`30m 00s`, `1h 15m` in every language). Cooldowns read `8.0s`, `24.0 giây`. Several caches of formatted text are keyed on the value without `GameText.Current.Version` (for example the stat sheet's display cache).

Server notices carry numbers as plain digit strings (`ChatLineFormatter`, `CommandFeedbackFormatter`). Some numbers are not quantities: coordinates, seeds, ports.

In the word file the same thing has several names (picture names of a Vietnamese capture: `card_longest`, `inventory_destroy`, `vault_donate`, `season_shop`, `attr_upgrade`, `skill_master`, `char_creator`, `enchant_panel`).

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one owner writes numbers.** One class in `Abstractions/Localization` writes every number a player reads: quantity, decimal, percent, compact. It has the marks of the active language and writes into a span, so a frame that allocates nothing today still does not. `TextArg` numbers, `MoneyText`'s text and the callers of the old formatters go through it. `PowerNumberFormatter`, `PowerNumber`, `WriteCompactNumber` and `MoneyText.Format` are deleted; nothing forwards.
- **D2, the marks are data.** `locales.ini` gives each language its group mark and decimal mark, both required (`en`: `,` `.`; `vi`: `.` `,`). Never the machine's culture, never an `if` on a language code. A quantity is grouped from four digits. A coordinate, seed, port or id is not grouped, and the call says which it passes. A digit string from a server notice that is a quantity is grouped on the client; nothing on the wire changes.
- **D3, compact cuts, never rounds up**, in every place: one truncated decimal and `K M B T`, as the player frame writes it today. The lucky wheel's `1K` comes from it too.
- **D4, decimals have no tail**: at most the places asked for, `7,5` and `8`, never `8,0`. The skill cell keeps the digits 281 gave it, with the language's decimal mark.
- **D5, one owner for time.** The time left of a training becomes a clock (`FormatClock`), as other running countdowns that have one keep it; a length of time (what a training will take) is words from the `[time]` keys, in up to two units and never rounded to a longer one (`1 phút 30 giây`, not `2 phút`). Countdowns that only name seconds, and the short labels under icons, stay words, as in the table. `FormatDuration` of the power formatter is deleted.
- **D6, cached text follows the language.** Every cache of a written number also turns on `GameText.Current.Version`.
- **D7, the words.** Running text spells the unit; only the small label under an icon abbreviates, with `s` and `p` (`g` reads as hours). `Hủy` alone means leaving a question undone; a deed that destroys or ends something has its own verb. Item cards, hints and the crafting summary say `giáp`, `máu`, `năng lượng`. The table below is the change; add a row only for a fault of the same kind.

| Key(s) | Old | New |
| :--- | :--- | :--- |
| `inventory.destroy.title` | Hủy vật phẩm? | Tiêu hủy vật phẩm? |
| `inventory.destroy.body_favorite` | …Hủy nó? | …Tiêu hủy nó? |
| `inventory.destroy.confirm` | Hủy đồ | Tiêu hủy |
| `inventory.clear_bag.body_favorite` | …Hủy hết? | …Tiêu hủy hết? |
| `social.action.remove_friend`, `social.confirm.remove_friend.title` | Hủy kết bạn | Xóa bạn |
| `skill_master.cancel_confirm_title` | Hủy tu luyện? | Dừng tu luyện? |
| `skill_master.cancel_btn` | Hủy | Dừng luyện |
| `social.directory.cancel_apply` | Hủy đơn | Rút đơn |
| item `*.hint` with `DEF`, `HP`, `MP` (about 26) | DEF và HP cao; …tăng DEF và MP; Nhẹ, HP cao | Giáp và máu cao; …tăng giáp và năng lượng; Nhẹ, nhiều máu |
| `tooltip.armor`, `tooltip.bonus_hp`, `tooltip.bonus_mp` | Phòng thủ {defense}; +{value} HP; +{value} MP | Giáp {defense}; +{value} máu; +{value} năng lượng |
| `tooltip.restores` | Hồi {hp} HP  {mp} MP  {st} thể lực | Hồi {hp} máu  {mp} năng lượng  {st} thể lực |
| `stat.unit_aspd`, `stat.unit_mspd`, `stat.unit_sta` | T.đánh; T.chạy; TL | tốc đánh; tốc chạy; thể lực |
| `profile.header` | TÊN NHÂN VẬT & SKIN | TÊN VÀ NGOẠI HÌNH |
| `forge.title` | Lò Rèn Thợ Rèn | Lò Rèn |
| `forge.socket.tab` | Khảm ngọc | Khảm Ngọc |
| `item.chitin_sabatons.name` | Giày Sắt Kitin | Giày Giáp Kitin |
| `death.no_diamonds` | …tại chỗ: quái vật hiếm khi rơi ra | …tại chỗ. Quái vật hiếm khi rơi kim cương. |
| `social.confirm.disband.body` | …và xóa toàn bộ thành viên? | …? Mọi thành viên sẽ phải rời bang. |
| `guild_vault.donate`, `donate_rest`, `donate_confirm` | Góp {gold}; Cấp sau: {gold}; Xác nhận {gold} | Góp {gold} vàng; Cấp sau: {gold} vàng; Xác nhận {gold} vàng (`en` gets `gold` too) |
| `skill_master.refused_diamonds`, `skip_confirm_body`, `shop_btn`, `skip_btn` | KC | kim cương |
| `season.shop.price` (both languages) | {count} xu lễ; {count} tokens | {count} {token}, the name the purse line shows |
| `season.shop.no_room` | Không đủ xu lễ, … | Không đủ đồ đổi quà, … |
| `status_effects.short.seconds` | {seconds}g | {seconds}s |
| `defence.banner.detail`, `net.banner.reconnecting`, `net.banner.offline`, `water.oxygen_left`, `furnace.time_left`, `world_boss.share` | {seconds}s, {near}s | {seconds} giây, {near} giây |

## Tasks

1. Before any change, tests that record today's English text and the Vietnamese text as it shall be (red) for: a price, an exact and a compact power, a percentage with a fraction, a training time, a cooldown, a notice with gold, a world map coordinate, a season price.
2. Tests, red on today's code: a compact 1,999,999 is the same in the frame, the bounty card and the skill window and is below 2; after a language switch each cached surface writes the new marks; a steady frame with money, vitals and skill bar allocates nothing.
3. ADR-141, then the owner and the marks (D1, D2), then the callers one kind at a time, each commit deleting what it replaces (D3 to D6).
4. The words (D7). Run the fit tests for every changed line that has a fixed width (vault buttons, season price, skill shop button, attribute rows); shorten the sentence around the word, not the word.
5. The guard: in `desktop/`, `InvariantCulture`, `CurrentCulture` and numeric format strings stand only in the owners of D1 and D5 and in a list of files with one reason each: text for a machine (files, environment, ports, ids, seeds, logs), dates, and reading what a player typed. A second check: no `vi` value holds `DEF`, `SKIN`, `KC` or `{…}s` outside the short icon labels.

One leftover of 264 on the way: the reference of the cut text stands in `TruncateToWidthTests` and in `UiTextTests`; one helper under `Fakes/` serves both, no assertion changes.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No wire or stored-form change. Server code is not touched.
- Both language files keep the same keys and placeholders. Every Vietnamese word carries all its marks.
- No allocation per frame where text is cached or written into a span today. At most seven constructor parameters.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] `git grep -nE "PowerNumber|FormatExact|FormatCompact|WriteCompactNumber|MoneyText\.Format" desktop tests` finds nothing of the old members.
- [ ] The guard of task 5 passes and fails when a `ToString("N0", ...)` is added to a window.
- [ ] In `vi` the tests of task 1 read `3.160`, `7,5`, `3,5%`; coordinates have no mark; in `en` only D2 (a comma from four digits), D3, D4, D5 and the table changed a text, each changed expectation named in the pull request.
- [ ] Every row of the table is done; the pull request lists added rows.
- [ ] The allocation test passes.
- [ ] Pictures `vault_donate`, `card_longest`, `attr_upgrade`, `skill_master`, `season_shop`, `stats_panel` in Vietnamese, or the pull request says they could not be taken.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The stat sheet's labels `HP`, `MP`, `Thủ`, `Mana` in item names, the game's terms `SM` and `TN`, other compact suffixes.
- Layout, fonts and windows' looks, the cut note under "remember me", server names in `resources/client/servers.ini`, what the server sends. Faults you find: list them in the pull request.
