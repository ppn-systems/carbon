# 312 — A village has a name

> **Type:** feat
> **Scope:** engine, server, desktop, resources
> **Depends on:** 167 (the list of HUD parts), 278 (`StructureTileBaker` and its neighbours), 283 (the words and `ChatLineFormatter`), 307 (the map)
> **ADR:** ADR-152 (new: a village's name follows from the seed and its place; the client works it out, nothing sends it; the sign is a village structure)
> **Declared paths:**
> - `engine/Carbon.Maps/Landmarks/**`, `engine/Carbon.Maps/Settlements/*.cs`, `engine/Carbon.Maps/Building/Structures/StructureKind.cs` (one value)
> - `engine/Carbon.Economy/Settlements/SettlementCast.cs`, `server/Carbon.Application/World/Commerce/WanderingTraderService.cs` (where they ask what a village is)
> - `resources/config/structures.json` (one entry), `resources/art/structures/village_sign.cvg.json` (new), `resources/art/catalog.cvg.json` (one entry)
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `desktop/Carbon.Desktop.Abstractions/Localization/**` (new files, and callers only otherwise)
> - `desktop/Carbon.Desktop.Hud/Villages/**` (new), `desktop/Carbon.Desktop.Hud/Minimap/**`, `desktop/Carbon.Desktop.Hud/Travel/**`
> - `desktop/Carbon.Desktop.Hud/{TopBanner,TopBannerQueue,TopCards,HudTopStack,HudElement,HudComposition}.cs`, `desktop/Carbon.Desktop.Hud/Elements/**` (new files, and callers only otherwise)
> - `desktop/Carbon.Desktop.Hud/Quests/QuestMarkText.cs`, `desktop/Carbon.Desktop.Hud/Bounties/{BountyBoardModalWidget,BountyBoardLayout}.cs`, `desktop/Carbon.Desktop.Hud/Targeting/**`, `desktop/Carbon.Desktop.Hud/Chat/{ChatLineFormatter,ChatLogPainter}.cs`
> - Caller edits only: `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs`, `desktop/Carbon.Desktop.Hud/Windows/{WorldMapWindow,WaystoneWindow,BountyBoardWindow}.cs`, `desktop/Carbon.Desktop.Hud/WorldExplorationTracker.cs`
> - `tests/engine/Carbon.Maps.Tests/**`, `tests/engine/Carbon.Economy.Tests/**`, `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/{CaptureWindowSamples,SceneCheck}.cs` (or where prompt 297 put their contents; new samples only)
> - `docs/adr/ADR-152-*.md`, `docs/villages-and-traders.md`, `docs/screenshots/312-*/**`

## Context

Read on master b0e53a7c1; prompt 307 changes the map after that.

- **Four names for all villages.** `WorldMapLandmarkNames` has one key for each kind (`world_map.landmark_river_village` and three more). Two river villages on one map are both "Làng ven sông".
- **There is no banner on entering a village**, though one would expect it. The top banners are level up, world event and achievement (`TopBanner`). `WorldMapLandmarkNames.Key(PointOfInterestKind)` has no caller but a test.
- **The client can work a name out.** `CharacterEnterWorld` and `WorldZoneTransfer` carry the world's seed, and the client generates the same ground and the same `PointOfInterestResolver` from it. A site is 320 tiles wide and holds at most one village, which never reaches into another site. The seed and the centre's tile, both also at hand for a village in the saved map (`MapLandmark`), are enough.
- **Working out where a far village is costs much**: 40 candidates for each of nine sites, with rivers (ADR-114 speaks of hundreds of milliseconds). For the village one stands in it is done already.
- **The land is the kind.** `VillageStyles.Of` gives four styles. The temperate one stands on plains, savanna, blossom woods and ancient forest, always on low, flat ground and at most 22 tiles from water; swamp and snow villages the same, desert ones at most 40.
- **What the server says about villages is a tile**: the wandering trader's notices carry the centre as x and y, `WaystoneList` carries name, kind, world, tile and biome of each waystone, the bed and Skyhaven. The client keeps the last list (`ITravelSession.Waystones`) until the connection is lost or the world is left; a refused command at another stone also empties it. It comes only when a stone is used, and nothing else tells the client where its stones and its bed are.
- **Quests and contracts name no village**: a talk goal is marked in Skyhaven only, other marks are an area, a cave or a portal, and a contract is a monster and a number. What they can say is what they lie near, or where the board stands.
- **"What is a village" stands three times** for `PointOfInterestKind`: `SettlementCast.IsVillage`, `MinimapIconCollector.IsVillage`, and in the branches of `VillageStyles`. (`MapLandmarkKinds.IsVillage` answers for `MapLandmarkKind`, another type; it stays.)
- **A village's buildings are real structures** (`VillageMaterializer`), put where nothing stands, each time the site is first needed after a start. A new piece therefore also comes to worlds that are saved.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes and colours are where to start from: change one when the picture is better for it, and say so.

- **D1, the rule is in the engine and gives a number.** `VillageNaming` in `engine/Carbon.Maps/Landmarks`: from the seed and the tile of the centre a number 0 to 47, the same on every machine. With the site (sx, sy) it is `a * (sx + 41 * sy) + b` modulo 48, floored for negative sites; `a` (one without a common divisor with 48) and `b` come from the seed. So two villages with one number are more than 2,000 tiles apart, whatever stands between them, and no neighbour has to be asked. It is no gameplay roll (ADR-026): it may use the public seed. `PointOfInterestKind` gets one place that says what a village is; the copies go.
- **D2, the language has the words.** Section `[village_name]` in both files, 48 names for each style (`temperate_00` to `swamp_47`), the lists below. Land and number choose the line. Vietnamese and English mean the same sort of place, not the same words. No name stands twice in a language, over all four lands. You may better a single name that reads wrong; the number of names stays. The keys are built in code, so `LocalizationStore.DerivedKeys` in the architecture tests lists them, or `EnglishKeys_AreAllUsed` fails.
- **D3, the client asks one class** for the name of a village from its kind and centre, without a new string when asked again. The server neither computes nor sends names. Two questions stand beside it, each its own class: *which village is the hero in* (from the resolver, asked again only when the hero's tile changes), and *which known village is near this tile* (among the villages on the explored map of this world, at most 96 tiles from its centre). For anything farther or not yet seen the texts stay as they are today; nobody computes a far site for a name.
- **D4, map**: the proper name instead of the kind; the sign already says the kind. The four `landmark_*_village` keys go, the legend's row stays. Their words move to four new keys for the line under D5's banner, outside `[village_name]`.
- **D5, a banner on entering**: the name in `UiPalette.TextWarm`, under it one short line that says the land ("Làng ven sông", "River village"), no plate, no sound, 3 seconds. It is the last in the queue of the top banners, whose own rules (the wait of 6 seconds, what gives way) hold for it; `TopCards` has ten positional parameters already and gets the card as an `init` property. One is in the village within its radius (36) and out of it 12 tiles beyond. That is outside the 44 tiles of the site's margin, so leaving is measured from the centre one remembers, not asked of the resolver; the same village is not announced again within five minutes. Reduce Motion: fade only.
- **D6, a sign at each entrance.** `StructureKind.VillageSign = 61`, one tile, not buildable, otherwise as the mailbox (a cost stands in the entry all the same), owned by the village like its houses; `VillageMaterializer` demands its entry as it does for the other pieces no palette holds, and it has a name in both languages. ADR-152 says why a piece no player can build stands in a village, as the bounty board does (ADR-027 D11). The plan of a village (`LandmarkLayout`) says where: beside the outer end of each main street that is at least 12 tiles from the centre, on dry ground of the village's level, off every path, paved tile and plot and not in front of a door. No room, no sign. Plots, streets and paved tiles stay exactly as they are, so `GeneratorVersion` stays 1 and nobody loses an explored map.
- **D7, the sign looks like the world**: a post and one broad board with a small roof, in square art pixels, light from the upper left, one dark outline, at most three values of wood, by the ten rules of `docs/art/look.md`. The board carries two rows of strokes, no letters. The name stands over it as the game's own caption, in the frame of the interaction prompt but without a key, while the hero is within 3 tiles and nothing to interact with is nearer.
- **D8, the places that speak of a village**:
  - the wandering trader's three notices say "tới {village}, ở ({x}, {y})" for a known village, also in lines already in the chat when the village becomes known (`ChatLogPainter` builds its rows again then, not each frame);
  - a waystone and the bed in the list say "gần {village}" instead of the biome when a known one is near; a name the player gave stays first;
  - the quest mark of an area or a cave adds "gần {village}" in the same way;
  - the bounty board's window has the village's name under its title when the board stands in one;
  - the target frame of a guard or trader in a village says "Tuần tra ở {village}": kind and place, cut like today when too long. `village_guard.kind` is "Tuần tra làng" ("Town patrol") today and becomes "Tuần tra" ("Patrol"), so that the village is not said twice. The trader's window is prompt 306's and stays out.
- **D9, own waystones and bed on the world map**, from the last `WaystoneList` the client still holds, and of it what lies in this world: a waystone sign in #6FC8FF with its name, a bed sign for home, ranked under villages, filtered with the landmarks, two rows in the legend. Before the first list there are none. A mark whose tile is loaded and holds no such structure is not shown. Nothing is stored and nothing new is asked of the server.

**The names** (Vietnamese/English, in the order of their numbers):

- temperate: Làng Sậy/Reedham, Bến Đá/Stonewharf, Đồi Chè/Leafhill, Xóm Bãi/Strandby, Bãi Dâu/Mulberry End, Làng Gạo/Millbrook, Cầu Gỗ/Timberbridge, Bến Lau/Rushford, Xóm Đình/Hallgreen, Gò Mít/Orchardby, Làng Vạc/Heronsgate, Đồng Lúa/Barleyfield, Cây Đa/Oldoak, Giếng Ngọc/Fairwell, Bến Trúc/Canebrook, Gò Vải/Cherryholt, Làng Chài/Fisherby, Vườn Cau/Ashgarth, Hai Bến/Twoford, Ao Sen/Lilypond, Bãi Ngô/Maizeley, Gò Thị/Appleford, Lò Gốm/Potter's End, Lò Rèn/Smithwick, Làng Mộc/Carverton, Đồng Xa/Farfield, Cầu Đá/Stonebridge, Bến Đò/Ferryham, Xóm Thượng/Overton, Xóm Hạ/Netherby, Làng Trầu/Ivybrook, Gò Dẻ/Chestnut Hill, Bến Mơ/Plumford, Làng Ong/Honeywell, Gốc Gạo/Redbough, Bãi Bồi/Newland, Làng Dệt/Weaverham, Cây Khế/Sorrelby, Bến Vông/Alderwharf, Đồng Hạc/Cranefield, Xóm Rẫy/Croftley, Làng Nghé/Calfden, Bến Nứa/Raftwick, Khe Trong/Clearbrook, Làng Tre/Willowbend, Đồng Dưa/Gourdley, Bến Xuân/Springford, Làng Đay/Flaxby
- desert: Giếng Cát/Sandwell, Bến Nắng/Sunhaven, Cồn Vàng/Goldendune, Làng Chà Là/Datewell, Gò Lửa/Emberhill, Đồi Cháy/Scorchby, Đất Son/Redearth, Suối Cạn/Drybrook, Giếng Sâu/Deepwell, Xóm Gạch/Claybrick, Làng Muối/Saltmere, Đá Đỏ/Redstone, Cồn Gió/Windover, Truông Cát/Sandreach, Xóm Nắng/Brightsand, Trảng Cát/Palesand, Bóng Cọ/Palmshade, Giếng Đôi/Twinwells, Làng Gai/Thornwell, Gò Mối/Moundby, Đồi Son/Rustmesa, Lò Ngói/Tilekiln, Bến Lạc Đà/Camelford, Hang Cáo/Foxden, Cồn Trăng/Moondune, Gò Bụi/Dustham, Suối Ngầm/Hiddenspring, Đá Dựng/Tallstone, Khe Đỏ/Redgulch, Giếng Vua/Kingswell, Làng Thảm/Loomsand, Trạm Nước/Waterstop, Cồn Sao/Stardune, Cát Lún/Sinksand, Đồi Trọc/Bareknoll, Làng Đất/Mudbrick, Gò Ưng/Hawkmesa, Bãi Rắn/Adderflat, Cửa Gió/Windgate, Xóm Lều/Tentham, Nước Trong/Clearwell, Giếng Mặn/Brackwell, Đồi Nghệ/Saffronby, Đá Vàng/Goldstone, Lò Đất/Kilnside, Ngõ Cát/Sandgate, Hàng Cọ/Palmrow, Suối Vàng/Amberspring
- snow: Làng Sương/Frostham, Đồi Tuyết/Snowhill, Bến Băng/Icewharf, Làng Thông/Pinewick, Gió Bấc/Northgale, Khe Lạnh/Coldbrook, Xóm Mây/Cloudcombe, Suối Băng/Icebrook, Bếp Hồng/Warmhearth, Than Hồng/Emberrest, Cầu Băng/Frostbridge, Đá Trắng/Whitestone, Hồ Gương/Mirrormere, Bãi Hươu/Harthollow, Làng Gấu/Bearhollow, Hang Sói/Wolfden, Xóm Củi/Cordwood, Làng Da/Furham, Đồng Trắng/Whitefield, Đêm Dài/Longnight, Sao Bắc/Northstar, Gò Tùng/Firhill, Bến Tuyết/Snowhythe, Lò Sưởi/Hearthstead, Suối Ấm/Warmspring, Làng Len/Woolby, Cồn Sương/Rimeholt, Đá Lạnh/Coldstone, Vách Băng/Icescar, Gió Hú/Howlgate, Khe Thông/Pinebeck, Sân Tuyết/Snowstead, Đồi Cáo/Foxfell, Bãi Cú/Owlmoor, Đông Chí/Midwinter, Rừng Già/Elderfir, Xóm Khói/Smokestead, Làng Thỏ/Hareby, Giếng Băng/Frostwell, Đèn Khuya/Lanternby, Bến Lặng/Stillhaven, Dốc Trắng/Whitebrow, Mái Dốc/Highgable, Tuyết Sớm/Firstsnow, Trăng Lạnh/Coldmoon, Làng Săn/Huntersby, Khe Hươu/Stagbeck, Hồ Lặng/Stillmere
- swamp: Đầm Sen/Lotusmere, Bến Đước/Rootwharf, Xóm Tràm/Paperbark, Rạch Cá/Fishcreek, Rạch Sâu/Deepcreek, Cầu Khỉ/Polebridge, Vũng Rêu/Mossmere, Đầm Cò/Egretmere, Làng Ếch/Frogham, Bưng Lác/Sedgemoor, Xóm Sàn/Stiltham, Lung Súng/Lilyfen, Rạch Dừa/Palmcreek, Bến Mù/Fogwharf, Gốc Đa/Figroot, Rạch Ráy/Taroford, Bãi Lầy/Mireby, Nước Đen/Blackwater, Xóm Đom Đóm/Glowfen, Bến Mắm/Saltroot, Đầm Rùa/Turtlemere, Hố Sấu/Crocpool, Rạch Lá/Leafcreek, Xóm Lá/Frondham, Làng Lươn/Eelby, Vàm Xưa/Oldmouth, Vàm Rộng/Broadmouth, Đầm Trăng/Moonfen, Bến Bè/Raftham, Rạch Chim/Birdcreek, Cồn Cò/Heronholm, Đìa Cá/Pikepool, Xóm Chuối/Plantainby, Rạch Mây/Rattanford, Ao Rêu/Mosspool, Đầm Lau/Reedfen, Nước Nâu/Brownwater, Bến Khỉ/Monkeywharf, Rễ Già/Oldroot, Lối Ván/Plankway, Xóm Muỗi/Midgeham, Đầm Quạnh/Lonemere, Rạch Cua/Crabcreek, Làng Dây/Vineholt, Mái Lá/Thatchfen, Bến Sương/Mistwharf, Rạch Đôi/Twincreek, Cửa Rừng/Junglegate

## Tasks

1. Before a change: captures of today, and a test that pins what a village places (positions, kinds, owners) over the sites of `PlacedStructureFingerprintTests` with signs left out of the count; it must pass before and after. Then the tests, red first where they name a fault:
   - The_same_seed_and_place_give_the_same_number (pinned values, negative sites too)
   - Two_villages_with_one_number_are_two_thousand_tiles_apart (the arithmetic over every pair of sites, and real worlds of seeds 1, 2, 42, 1337)
   - Every_land_has_48_names_in_each_language_and_none_twice
   - A_name_is_found_without_an_allocation
   - A_sign_stands_beside_the_street_and_blocks_no_path_and_no_door (four styles, several seeds; the villagers' ways stay open)
   - A_saved_village_without_signs_gets_them_and_nothing_twice
   - A_sign_cannot_be_built_or_taken_down_by_a_player
   - Entering_is_announced_once_and_not_when_one_walks_along_the_edge
   - A_village_nobody_has_seen_has_no_name_and_no_site_is_computed_for_it
   - A_waystone_near_a_known_village_says_so_and_keeps_the_name_it_was_given
   - The_bed_is_on_the_map_only_after_the_list_and_only_in_its_world
   - A_broken_waystone_leaves_the_map_when_its_tile_is_seen
2. ADR-152, then D1 and D2; D3 and D4; D6 and D7; D5; D8; D9: one commit each, the old code deleted in it. Take captures often, look at them at full size, and go on until they are beautiful, not only correct.
3. Captures for the pull request, before and after side by side, Vietnamese client and one in English, 1280x720, at most 12 files of 200 KB: worldmap_village, worldmap_far, waystone_window, the four `village_*` with a sign in view by day, one by night (`CARBON_DEBUG_SPAWN_OFFSET` brings the hero to a sign, which the view from the centre does not reach), the banner on entering (new scenario, two frames), the bounty board in a village, a map with a waystone and the bed (new sample).
4. `docs/villages-and-traders.md`: the names, the sign.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): the number, the words, where the hero is, what is near, the banner's time and its drawing are classes of their own; more partial files are no split. At most seven constructor parameters.
- No packet, field, opcode, table or map file changes; the only new value a store or the wire holds is the structure kind, in the forms that exist.
- Old code goes in the commit that replaces it. No forwarding member, no interface with one implementation.
- 0 bytes a frame in steady state, no new draw call a frame with no sign, banner or map in view. The server's tick is untouched but for the signs of a village it builds.
- A test that pins generated structures may change only by the signs; say which numbers moved. Placeholders are equal in both languages, every letter is in the fonts.
- Zero warnings, no suppression; no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 1 pass, and the pin of what a village places did not change.
- [ ] `git grep -nE "landmark_(river|desert|snow|swamp)_village" -- desktop resources tests` finds nothing, and one place in the code says which values of `PointOfInterestKind` are villages.
- [ ] `GeneratorVersion`, `WireProtocol.Version` and the version of the map file are the base's.
- [ ] Two clients in one world, one Vietnamese and one English, show the same line number for one village, by a test.
- [ ] Name, banner and sign are readable in each capture, and Reduce Motion is covered by a test. The pictures are linked, with the frame figures (`CARBON_FRAME_STATS=360`) of base and branch at a village.
- [ ] No existing assertion got weaker. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Names for shrines, caves, lakes or lands; renaming a village; names in commands (`/locate` keeps its words); roads or signposts between villages; new quests or contracts about a village; what traders sell.
- Telling the client its waystones and bed before a stone is used: that needs a change of the wire.
- Faults you find: list them in the pull request, do not repair them.
