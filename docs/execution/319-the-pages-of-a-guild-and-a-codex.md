# 319 — The pages of a guild and a codex

> **Type:** feat
> **Scope:** desktop, resources/localization
> **Depends on:** 169 part 2 (it moves the input of the social and the player window into them), 297 (it divides the capture tool), 305 (it edits the text calls of these windows), 312 (it edits the language files)
> **ADR:** none (docs/art/look.md, ADR-111 and ADR-141 keep their rules; docs/art/hud-ui.md gets the two changes named in task 4)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Social/Tabs/{SocialGuildTab,GuildLayout}.cs`, new files under `desktop/Carbon.Desktop.Hud/Social/Guild/**`
> - `desktop/Carbon.Desktop.Hud/Social/{SocialGlyphs,SocialModalWidget,SocialTimeFormatter}.cs`, `desktop/Carbon.Desktop.Hud/Social/Tabs/{SocialGuildCreatePage,SocialGuildDirectoryPage}.cs` (where the crest is drawn)
> - `desktop/Carbon.Desktop.Hud/Codex/**`
> - `desktop/Carbon.Desktop.Hud/Character/{CharacterNumbersCard,CharacterStatsPreview,CharacterSheetLayout,CharacterSheetModalWidget,AttributeList,AttributeQuestion}.cs` and new files beside them
> - `desktop/Carbon.Desktop.Ui/Controls/{UiPixelGlyph,UiPixelGlyphs}.cs` (one sign)
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - Caller edits only: `desktop/Carbon.Desktop.Hud/Windows/{SocialWindow,CodexWindow,CharacterTab}.cs`, `desktop/Carbon.Desktop.Hud/Inventory/InventoryHeroCard.cs`, `desktop/Carbon.Desktop.Hud/PlayerFrame/PortraitBust.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/**` (samples and preview words only)
> - `docs/art/hud-ui.md`, `docs/social.md`, `docs/progression.md`, `docs/screenshots/319-the-pages-of-a-guild-and-a-codex/**`

## Context

The bag, the trader, the map and the menus were made beautiful. These three windows got the frame and the shared parts, and stayed lists of words. Beside `docs/screenshots/one-skin/vi_inventory_open.jpg` and `docs/screenshots/307-a-map-worth-unfolding/worldmap_open.png` one sees it at once (names in brackets are scenarios of `tools/screenshots/scenarios.txt`):

- **Guild (`social_guild`).** The eye meets three coloured buttons: ember "Nhắn riêng", red "Mời ra", red "Giải tán bang". The guild itself is a crest of 18 x 22 units, drawn with smooth lines and the same for every guild, and one grey line of five facts. Choosing oneself leaves a card without a thing to do, and the leader, who often stands first, is chosen when the page opens. A guild of one has no word of what to do.
- **A notice does not fit its card.** It may have 160 letters. `DrawNotice` wraps it at 262 units, about 43 letters a line, into 36 units of height, and nothing cuts it: the fourth line leaves the card and lies on the next one.
- **Codex (`codex_bestiary`, `codex_boss`).** 45 species are a list of words, 13 rows at a time, and for a new hero 45 times `???` (`docs/screenshots/240-a-window-tells-all-it-knows/codex_boss_vi.png`). The one picture has 128 units; the shade of a monster never met (`20, 24, 30`) can hardly be seen on its cell. "Hạ gục 5 lần" does not say how many are done. The lower half of the page is empty.
- **Sheet (`stats_panel`, `title_sheet`).** The window about the hero does not show the hero. The loudest thing is nine red prices, and red alone says that they cannot be paid (hud-ui rule 11 forbids that). A value that a point would change differs by colour only. No value says what it does.
- **Words.** The sheet says `HP`, `MP`, `Thủ`, `Kháng`, `ST bạo`, `TN`, `SM`, while the bag and the cards of items say `Máu`, `Năng lượng`, `Giáp`, `Chí mạng`. `Bạo kích` and `Chí mạng` are one thing, `Lực` and `SM` too. `"/s"` stands in code, outside the language files.

The code under it:

- `SocialGuildTab` (525 lines) filters the roster, decides who is chosen (and writes that into the state while drawing), draws five cards in two passes and takes their clicks. The rights over the chosen member and the places of his buttons are worked out three times: for the faces, the labels and the click.
- `CodexBestiaryPage` (473 lines) filters, keeps two scrolls, and draws the list, the figure, the facts, the places and the drops with an item card. What the kills have taught is asked at nine places, the grid of drops is built at eight. The atlas page writes the row of a monster (name, `???`, count) once more.
- `CharacterStatsPreview` (360 lines) works out the numbers of a hero and also writes them. A value is a number from 0 to 13 that two `switch` blocks and a list of rows in `CharacterNumbersCard` must agree on.

The social window is 688 x 508 and never shrinks, the codex at most 940 x 590 and gives up rows, the sheet 568 x 516 and scales. The smallest window is 960 x 540; at UI scale 0.75 its canvas is 1280 x 720.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

`docs/art/look.md` holds the ten rules, `docs/art/hud-ui.md` those of a window; read both. The ones that decide here:

1. ONE FOCAL POINT PER PAGE: the crest, the creature, the hero. Actions are quiet until they are wanted.
2. THE WORLD IN SQUARE CELLS, the panel smooth. No thin vector line in a crest or a sign.
3. MEANING IS NEVER COLOUR ALONE, and never a coloured outline.
4. EMPTY SPACE IS CALM; an empty state is one line of what there is to do in the game, never which control to click.
5. Three text scales, 8 px grid, shared parts. Sizes of the windows stay.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1, a guild has a crest.** 44 x 48 units in cells of 2 units, lit from the upper left, `#0F172A` around it. One of six fields (calm, dark tones) and one of four devices (crown, flame, tower, leaf) come from a stable hash of the tag alone: every client draws the same, on every machine, and nothing is sent or stored. `GuildCrest` says which, a painter draws it. The guild list draws it at half the size, the page for a new guild from the tag typed so far. `DrawGuildCrest` goes.
- **D2, the guild page** (656 x 410):
  - Banner, 68 high: crest at 12 from the left, `[TAG] Name` in the title scale, under it three facts with a light number and a muted word: `#3` hạng, `224K` sức mạnh, `6/50` thành viên · 4 trực tuyến. The day of founding and the full numbers are its tip. At its right end two buttons of 104 x 26, one over the other: guild chat, and leave or disband. Both are secondary; the question that follows stays red.
  - Roster, 362 wide: search and the two chips, then the list, 274 high: six whole rows of 44. The line "Chức vụ" goes; one's own row says "Bạn" after the name.
  - Notice, 104 high: four lines of caption text, which need 58 units, so the title takes 20. 160 letters of ordinary text, Vietnamese or English, stand inside; one of wide letters (160 `W` need eight lines) ends in dots on the fourth line and is whole in a tip. Nothing leaves the card. The server turns line breaks into spaces.
  - Chosen member, the rest: name, rank and power, presence, the buttons that apply. "Nhắn riêng" is secondary, "Mời ra" is the only red. For oneself the card says one's rank and what it may do, from `GuildPermissions`. The page opens on the first other member; reading who is chosen changes no state.
  - Invite, 52 high, for ranks that may.
- **D3, empty states of the guild**: alone in it: "Bang mới có mình bạn. Rủ người cùng chơi vào bang." under the own row (without the second sentence for a rank that may not invite); nobody online: "Chưa có ai trực tuyến."; no name found: "Không có thành viên nào tên như vậy.".
- **D4, the bestiary is a wall of creatures.** The list becomes cells of 78 x 80, 4 across and 5 rows, 4 apart, scrolled by whole rows: the figure 56 high standing still, kills at the lower right, the star of a boss at the upper right, the ember bar for the chosen one. One never met is a shape in one tone that stands off its cell (start at `#2A3548`), no name. The name is the tip of the cell (`???` for one never met). Filters stay.
- **D5, the page of a creature**: a stage of 192 x 160 with a floor in the colour of the first land known (plain glass when none is), the creature on it, moving once met and still with Reduce Motion. Beside it, 312 wide: name in the title scale, level, then health, attack and armour as three lines, word left and number right. Under them the way of knowledge: a gauge with marks at 1, 5 and 10 kills and one line of what is next, "Còn 2 lần hạ nữa: biết chỉ số" (then the drops); known to the end, "Đã hạ 30". The marks come from `BestiaryTiers`, a boss has the one mark it needs. Places and drops follow as today; unknown drops are three empty cells with a question mark, no count that gives anything away.
- **D6, the atlas takes the same cells** for who lives in a land, in its right pane, in place of its rows. Compendium and achievements keep their look.
- **D7, the sheet shows the hero.** Left card, 212 wide: name across the card; under it the bust of one's own look in a well of 52 with the realm's colour (as in the player frame), and beside it title or realm, level, power, and a gauge of the way to the next realm whose tip has the exact numbers. The 14 values in their three groups follow, all in view, their words in the caption scale: a line has 180 units, and "Sát thương chí mạng" with its number and the arrow of D8 does not fit in the body scale.
- **D8, raising an attribute.** The potential is one number in the title scale beside its sign, a new pixel sign of 7 x 7. A row has name and `n/max`, what a point gives, a thin gauge of `n/max` at its foot, and the price as sign and number. A price that can be paid is light and its plus ember; one that cannot is muted, with the cross of `UiGlyphs.DrawLacking`, not red. When the potential pays for none of the open prices one line under the header says "Hạ quái để có tiềm năng.". A value a point would change is green with a small arrow up before the new number.
- **D9, a value says what it does.** Hovering one of the 14 values opens a `TextTip` with its numbers, from the synced rules: "Giáp 120: đòn vật lý của quái cùng cấp yếu đi 41%. Cao nhất 75%." or "Hồi máu: 4,8 mỗi giây, ngoài giao tranh.". An attribute's tip says what one point gives, what the spent ones gave and which realm allows more. By keyboard the tip comes with the focus on a plus. No rule or cap is written as a number in client code or in a language file; percentages come from `MitigationConfig` and the caps of the config, at the hero's level, as the sheet's own do.
- **D10, one round of words**, `vi` and the labels of `en`; the keys below, and more only for a fault of the same kind:

| Key(s) | vi | en |
| :--- | :--- | :--- |
| `attribute.max_health`, `max_mana` | Máu; Năng lượng | Health; Mana |
| `stat.max_hp`, `max_mp`, `hp_regen`, `mp_regen` | Máu tối đa; Năng lượng tối đa; Hồi máu; Hồi năng lượng | Max health; Max mana; Health regen; Mana regen |
| `stat.atk`, `matk`, `def`, `mres`; `inventory.row.attack` | Tấn công; Sức phép; Giáp; Kháng phép; Tấn công | Attack; Spell power; Defense; Magic resist; Attack |
| `stat.crit`, `crit_dmg`, `atk_speed`, `move_speed` | Chí mạng; Sát thương chí mạng; Tốc độ đánh; Tốc độ chạy | Critical; Critical damage; Attack speed; Move speed |
| `stat.unit_*` | the same words in small letters; `tốc đánh`, `tốc chạy` stay | the same words in small letters |
| `character.potential_exact`, `tn_cost`, `power_exact`, `attr_need_realm`, `respec_*`, `tooltip.respec_consumable`, `skill_master.cancel_confirm_body` | tiềm năng, sức mạnh, no `TN` or `SM` | potential, power |
| `skill.*.summary` with `HP`, `MP`, `ST` | máu, năng lượng, sát thương | health, mana |
| `status_effects.magnitude.damage_percent` | {percent}% máu tối đa mỗi {interval} | stays |
| `codex.monster_attributes`; `enchanting.budget.defense` | three lines Máu, Tấn công, Giáp; Giáp {used}/{max} | Health, Attack, Defense; stays |
| `social.guild.banner_stats`, `social.directory.detail_stats` | sức mạnh, sức mạnh trung bình | power, average power |

  `SM` and `TN` stay only as short labels beside a number where room is short: `hud.*`, the second line of a row in the social window, `quest.reward_xp`. "Mỗi giây" comes from the language files.
- **D11, the parts of the guild page**: the roster (filter, counts, who is chosen; no drawing), and banner, member list, notice, chosen member and invite, each a class that draws its card and takes its press from one layout. What may be done with the chosen member and where each button stands is one value, asked by face, label and click. The page only puts them together and stays the one `ISocialPage`.
- **D12, the parts of the bestiary**: which species show and which is chosen (no drawing); the cell of a monster, shared with the atlas; the page of the chosen one; its drops with their card. What the kills taught and the grid that follows are worked out in one place.
- **D13, a value of the sheet has a name.** One list, in the order of the sheet, holds for each value its group, words, writer and tip; the 0 to 13 and their two `switch` blocks go. `CharacterStatsPreview` keeps the numbers; writing them, and what a point gives, is a class of its own, which bag and question use too.
- **D14, keyboard, wheel and size.** All that is clicked today is reached by Tab in reading order; Tab passes the cells in view and a focused cell has its tip. The wheel moves the roster and the wall by one row, the drops when the pointer is over them. Everything fits at 1280 x 720 of canvas; the codex on a lower canvas shows fewer whole rows, and when the drops would lose their last row (a slime has five rows of places) the stage is 128 high instead of 160.
- **D15, three pull requests**, one session, one branch each: the sheet with the words (D7 to D10, D13), then the codex (D4 to D6, D12), then the guild (D1 to D3, D11).

## Tasks

1. Before each part, on the old code: captures, and a recorded run through `WindowRecordStage` (it takes any window) that pins what a click, a drag, the wheel, Enter and Tab do on the page: requests sent, page, selection, open question. The answers stay the same through the split; only points move with the layout, and D2 changes who is chosen first. Then the tests, red first where they name a fault:
   - The_longest_notice_stays_in_its_card (ordinary text in both languages, and 160 wide letters)
   - A_guild_page_opens_on_somebody_else, Drawing_a_page_chooses_nobody
   - A_crest_is_the_same_for_the_same_tag, with its values pinned
   - A_creature_never_met_gives_no_name, in cell, tip and page
   - The_way_of_knowledge_names_the_next_step (0, 1, 4, 5, 9, 10 kills, and a boss)
   - A_tip_of_armour_says_the_rule_of_the_config (change the config, the number follows)
   - A_price_that_cannot_be_paid_has_its_cross
   - Every_label_of_the_sheet_fits (both languages, highest values, name of 20 letters)
   - No_vietnamese_word_of_a_sheet_is_an_abbreviation, over the values of `[attribute]`, `[stat]`, `[skill]` and `[character]`: none has the word `HP`, `MP`, `ST`, `TN` or `SM`
   - The three pages allocate nothing in a steady frame, with a tip open too
2. The split of a part first, with its record unchanged, then its look, each commit deleting what it replaces. Look at the captures at full size and go on until they are beautiful, not only correct.
3. Captures, before and after side by side, Vietnamese client, 1280x720, one of each window also in English and at 960x540: `social_guild`, `social_no_guild`, `codex_bestiary`, `codex_boss`, `stats_panel`, `stats_panel_hover`, `title_sheet`, `inventory_open`; new: a guild of one, a member's view with the longest notice, a bestiary of a new hero, a tip on armour, a sheet with potential to spend. The mouse of `stats_panel_hover` is a fixed point (`880,209`); move it if the plus moves. JPEG, at most 200 KB each.
4. The sample guild of the capture tool gets a total power that is the sum of its members (today 224 beside members of up to 48,000; the sum is 224,000). The documents of the declared paths: in `hud-ui.md` the three pages and two changed rules: an exit which always stands on a page is secondary (rule 3 of "Rules"), and a shortfall is muted with its cross, not in the danger colour (rule 2 of "Making windows", for the sheet); pictures and words in `social.md` and `progression.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): what shows is apart from what draws; a rule stands once; more partial files are not a split. At most seven constructor parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation, no language key nobody reads.
- 0 bytes per frame in steady state, no new texture, no more draw calls than the base; at most +0.3 ms CPU p50 with the wall open (`CARBON_FRAME_STATS=360`, before and after).
- No wire, stored-form, server or engine change; no new package or project. What a player does not know yet is not shown anywhere, colour of a floor and number of cells included.
- Every Vietnamese word carries all its marks; both files keep the same keys and placeholders. When a word does not fit, change the room or the sentence, not the word into letters.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, those that name a fault failed before, and each record's answers did not change but for D2.
- [ ] No type touched under `Social/Guild`, `Codex` or the sheet has more than 250 lines (`CodexItemUses` and `CodexAchievementsPage` may stay); `SocialGuildTab` and `CodexBestiaryPage` only put parts together.
- [ ] `git grep -nE "DrawGuildCrest|DisplayRowCount|StatLabel\(" -- desktop tests` finds nothing.
- [ ] The pull requests show the pictures of task 3, the frame figures of base and branch, types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker; the ones the decisions change are listed (the place of the leave button, the old words, values asked by number).

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Friends, invites, blocked players, the guild list and the page for a new guild beyond the crest; the vault; the skill windows beyond their words.
- Compendium and achievements; the drawings of the monsters; new facts about a creature.
- A crest that players choose (it needs the wire); sorting or paging of the roster; new ranks or rights.
- The hints of items in English, the labels on the HUD. Faults you find: list them in the pull request, do not repair them.
