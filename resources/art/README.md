# Carbon Declarative Vector Art (`resources/art/`)

Thư mục này chứa toàn bộ bản vẽ vector 2D khai báo bằng JSON (`.cvg.json`) cho **nhân vật, quái vật, NPC, vật phẩm, cây cối/tài nguyên, quần xã (biome) và công trình** — **0% ảnh raster (`.png`/`.jpg`)**, biên dịch trực tiếp thành bảng tra `O(1)` khi khởi động và bake tĩnh vào terrain/vẽ qua `GeometryBatch`.

## Cấu trúc thư mục
- `catalog.cvg.json` (`schemaVersion: 2`): Bảng ánh xạ ID toàn cục cho `characters`, `monsters`, `npcs`, `items`, `props`, `biomes`, `structures` và `houses`. Danh sách ID và số lượng chỉ nằm ở file này.
- `characters/base_hero.cvg.json`: Rig cơ sở duy nhất cho người chơi (`supportsModularHuman`, tag `role`).
  Các clip đòn đánh (`jab`, `hook`, `slash_fore`, `slash_back`, `thrust`, `overhead`, `bow_shot`, `staff_cast`) đặt keyframe đúng ranh giới chuẩn bị / ra đòn / thu đòn của `HeroAttackTiming` (`phaseMarks`), xem `docs/art/combat-animation.md`. Mỗi keyframe có thể khai báo `ease` (`linear`, `in`, `out`, `inOut`, `back` = vượt quá rồi dừng đúng key, `hold` = giữ nguyên tư thế đến key sau; mặc định `inOut` = smoothstep) cho đoạn chuyển động đi ra từ key đó.
  Mỗi clip có thể khai báo `blendIn` (giây): khi actor chuyển sang clip này, tư thế của clip trước mờ dần trong khoảng đó (mặc định 0.1 s cho clip lặp, 0.04 s cho clip một lần như đòn đánh). Đòn đánh bị cắt trước khi hết pha active thì chuyển ngay, không trộn (ADR-063).
  Clip `walk` (và `run` nếu có) khai báo `strideLength`: số đơn vị thế giới actor đi được trong một vòng clip. Nhịp bước chạy theo quãng đường thực tế nên chân không trượt khi bị làm chậm, lội nước hay chạy nhanh; thiếu `strideLength` thì lấy 2.5 × `worldHeight`. `strideLength` đặt theo tốc độ tuần tra (0.6 × `speed` trong `monsters.json`) và co theo chiều cao được vẽ. Quái và thú cưng nhanh hơn 1.3 lần tốc độ tuần tra (người: 1.3 lần tốc độ của `walk`) phát `run` nếu có, nếu không thì bước rộng gấp 1.4 và ngả người.
  Rig người chơi và quái phải khai `"build"`: `person`, `giant`, `beast`, `crawler`, `flyer`, `swimmer` hoặc `ooze` (file `builds/*.cvg.json`, liệt kê ở mục `builds` của `catalog.cvg.json`). Build nói xương nào là chân (`legs`), cách nhấc bước và dừng (`weight`) và hai động tác nhỏ khi đứng đợi (`acts`, `gestures` — clip cộng thêm; clip cùng tên của rig được ưu tiên). Thiếu hoặc sai từ thì gói bị từ chối, kèm tên file; dân làng mặc định là `person` (ADR-179).
  Clip đòn đánh cầm vũ khí có thể khai báo `wrist`: 5 góc (độ) của vũ khí so với cánh tay tại các key apex, cock, impact, follow-through, settle. Cuốc chim dùng clip `overhead_pick` với cùng mốc thời gian của `overhead`.
  Rig có thể có clip `hurt`: key đầu tiên là tư thế bị đánh mạnh nhất, cộng thêm lên clip đang chạy khi trúng đòn; thiếu clip này thì dùng tư thế dựng sẵn trong code (đầu và thân ngả ra sau).
  `"secondary": { "cape": {...}, "tail": {...} }` ở cấp rig gắn lò xo cho xương `cape`/`tail` (`stiffness`, `damping`, `velocityGain` rad trên mỗi đơn vị/giây, dấu chọn phía vung): áo choàng và đuôi trễ theo chuyển động và vung tiếp khi dừng lại.
  Rig quái có thể khai báo `deathStyle`: `collapse` (mặc định, sụp xuống và nghiêng), `splat` (bẹp thành vũng), `dissolve` (mảnh dần và bay lên), `topple` (đổ nghiêng sang một bên).
  Rig quái có thể khai báo `phasePalettes` với khóa `phase2` và `rage`: mỗi mục đổi màu của tên trong `palette` khi boss sang pha đó (`eye` đổi cả ánh mắt ban đêm; dùng `#FFB020` cho pha 2, `#FF3B30` và lõi `#FFD5A0` cho cuồng nộ). Hình có `tag` `phase2` hiện từ pha 2, `rage` chỉ hiện khi cuồng nộ, `intact` ẩn khi cuồng nộ; thẻ khác làm rig không nạp được. Đồ họa thấp chỉ đổi màu. Hạng quái hiện trên thân (mực viền, sừng, mảnh bay) chứ không bằng vòng quanh người.
  Rig quái có một clip cho mỗi cách nó đánh (ADR-158): `attack` (hoặc `meleeClip`) cho vung, `attack_slam` cho dậm, `attack_bow` hoặc `attack_cast` cho bắn, `attack_spell` cho phép, `attack_leap` cho vồ. Quái đi kèm game không được thiếu clip nào; rig của mod thiếu thì dùng `attack`.
  Rig quái có thể khai báo `meleeClip` (clip đòn cận chiến, mặc định `attack`) và `windupTremble` (biên độ rung, đơn vị thế giới, trong 20 % cuối pha chuẩn bị đòn).
  Rig nhân vật có thể khai báo `skillClips`: map từ loại hành động kỹ năng (lower_snake, ví dụ `spin_slash`, `volley_shot`) sang tên clip; kỹ năng không có trong map dùng clip chung `slash` hoặc `cast`.
- `monsters/*.cvg.json`: mỗi quái vật trong catalog kèm keyframe animation `idle`, `walk`, `attack`. Sáu loài thuần được có thêm `rest` (ngồi hoặc nằm nghỉ, `rest_side` cho hướng ngang khi dáng khác) và `shake` (giũ nước).
- `npcs/*.cvg.json`: mỗi NPC của `resources/config/npcs.json` một rig riêng (gắn theo `archetypeId`), chỉ có clip `idle` và `walk`. Trời tối, rig có `afterDark` (`shapes` thêm vào, `lights` thay cho đèn thường) đổi đồ: lính canh cầm đèn lồng, hình `tag` `day` cất đi. Hình `tag` `spark` (tia lửa thợ rèn) không vẽ ở đồ họa thấp. Chân dung (bust) bỏ chân, `spark` và hình `tag` `beside` (vật đứng dưới đất cạnh người, như cái đe).
  Rig của người có thể khai báo `look` (`skin`, `skinShadow`, `hair`, `hairHighlight`, `iris` dạng `#RRGGBB`; `hairPart`, `eyeStyle` là chỉ số tùy chọn chủng tộc; `hairLine` theo đơn vị thiết kế): game vẽ mặt (có chớp mắt) và tóc như nhân vật người chơi, shape thuộc xương `headgear` vẽ sau cùng.
  Rig khai báo `animationsFrom` mượn clip của file khác và có thể có thêm clip riêng; clip riêng được ưu tiên (người trong làng mượn `walk` của `village_merchant`).
  Trong `idle`, dụng cụ nằm ở xương `aura`/`tail` hoặc ở tay, và key đầu tiên đặt nó trong tay (`ReduceMotion` giữ tư thế đầu).
- `items/*.cvg.json`: vật phẩm, công cụ, vũ khí, tài nguyên và trang bị.
- `props/*.cvg.json`: 24 cây cối, bụi rậm (kể cả bụi khô sa mạc `dry_bush` và cỏ đụn cát `dune_grass`), xương rồng, nấm (kèm biến thể phát quang hiếm), mỏ khoáng sản, tinh thể và đền cổ (`groundShapes`, `canopyShapes`, `remnantShapes`, `paletteVariants`, `light`). Gốc tọa độ `(0, 0)` tại chân prop.
- `biomes/*.cvg.json`: 14 biome chuẩn hóa `displayName` tiếng Anh sạch đẹp, bảng màu mặt đất/minimap/vách đá 4 sắc độ (`cliffBase`, `cliffStrata`, `cliffHighlight`, `cliffShadow`) và 3 biến thể chi tiết bề mặt `detailVariants` trong không gian tile `[0..32]`. Khối `surface` mô tả trường màu mặt đất liên tục (`pattern`: `patches`, `dunes`, `strata`, `drifts`, `peat`, `rock`, `water`; `colors`, `accent`, `variation`, `grain`) và danh sách `decals` (lớp trang trí rải ngẫu nhiên trong tile: `chance`, `maxCount`, `placement` = `any`/`dry`/`shore`, `jitter`, `variants`; `field` = `flora`/`litter`/`drift` gom lớp thành từng cụm theo một trường nhiễu, mặc định rải đều), shape có `bend: true` thì phần trên đung đưa theo gió (cỏ, lau, đầu hoa); tất cả được bake tĩnh vào mesh chunk.
- `structures/*.cvg.json`: 8 công trình xây dựng (`WoodWall`, `StoneWall`, `WoodDoor`, `StoneDoor`, `WoodFloor`, `StoneFloor`, `RoofPillar`, `ForgeAnvil`) trong không gian tile `[0..32]`, hỗ trợ riêng `openShapes` cho trạng thái cửa mở. Art có thể tự vẽ từng hướng: `shapes` là mặt nhìn về nam, `northShapes`, `eastShapes`, `westShapes` là mặt nhìn về bắc, đông, tây (đủ cả ba hoặc không có cái nào). Hướng là nơi mặt trước nhìn tới: `StructureRotation.North` vẽ mặt nam, `East` (quay 90° theo chiều kim đồng hồ) vẽ mặt tây, `South` vẽ mặt bắc, `West` vẽ mặt đông. `northShapes` vẽ trên footprint gốc, `eastShapes`/`westShapes` trên footprint đã hoán đổi rộng và cao. Art có bản vẽ riêng không bao giờ bị xoay; không có thì xoay theo record. Bóng tiếp xúc, ghost và công trường dùng cùng bản vẽ. Shape có `hangs: true` là vải treo và những gì nằm trên nó (sọc, huy hiệu): đường treo phía trên (điểm cao nhất của các shape `hangs` trong bản vẽ) đứng yên, gấu vải bị gió đẩy về đông nhiều nhất hai art pixel; dưới mái và trong hang vải đứng yên.
- `structures/*.cvg.json` có thể khai báo `traces`: vết để lại trên nền quanh công trình (vảy sắt, mùn cưa, vòng tro, rơm, than), tối đa 12 hình `rect` với `shade: 0`, không viền, tối đa 3 màu, không xa hơn một ô tính từ footprint. Mỗi ô chỉ vẽ phần vết rơi trong chính nó; không có vết trên mặt nước, ở công trình đã hỏng, hay xuyên tường từ trong mái ra ngoài. Đồ họa thấp không vẽ.
- `houses/*.cvg.json`: đồ vật của một nhà, liệt kê ở mục `houses` của `catalog.cvg.json` (`id`, `file`); gói mod thay một món bằng cách khai cùng `id`. `on` là `wall` (mặt tiền, hộp rộng tối đa 48, cao 30, chân ở `y = 30`) hoặc `deck` (mái đất nện, hộp tối đa 21 × 15); `homes` là `home`, `smithy`, `shop`; `walls` là `plaster`, `stone`, `clay`. Chỉ nhận hình `rect` với `shade: 0`, không viền, tối đa 14 hình (một hình là một quad); sai thì gói bị từ chối, kèm tên món. Một nhà lấy hai loại đồ treo tường và lặp lại chúng.

## Quy ước & Kiểm tra
1. Mọi `polygon` phải **lồi (convex)** và có từ **3 đến 12 đỉnh**.
2. Toàn bộ DTO JSON được sinh mã nguồn Native-AOT thông qua `CvgJsonContext`.
3. Chạy `dotnet test tests/desktop/Carbon.Desktop.Tests/Carbon.Desktop.Tests.csproj` để xác thực đủ 100% file và đảm bảo `RasterImagesFound == 0`.

## Phong cách icon vật phẩm (`items/`)
Icon được vẽ trong hộp thiết kế `[-10..10]` (20 đơn vị, `VectorRigRenderer.DrawItemIcon`) theo phong cách pixel-art sắc nét: silhouette đậm, tương phản sáng/tối rõ, mỗi vật liệu một bảng màu hẹp, khối highlight/shadow phẳng (không gradient).

1. **Viền:** mỗi phần chính có `outlineColor` `#0F172A`, `outlineThickness` `1.0`. Khối highlight, shadow và chi tiết nhỏ không có viền.
2. **Ánh sáng từ trên-trái:** mỗi phần chính = 1 polygon nền + 1 khối **highlight** (nền sáng thêm 25 điểm lightness HSL, đặt phía trên-trái, thụt vào ~0.75 để viền vẫn lộ) + 1 khối **shadow** (nền tối đi 25 điểm, đặt phía dưới-phải; với nền rất tối thì giảm bớt để shadow không lẫn vào màu viền). Phần nằm ngang lấy sáng từ trên, phần đứng lấy sáng từ trái.
3. **Kim loại:** lưỡi kim loại có một `line` trắng `#FFFFFF` dày `0.7` dọc theo cạnh sắc.
4. **Đá quý/tinh thể:** thêm một chấm specular trắng nhỏ (`ellipse` bán kính ~0.4–0.6, không viền) ở góc trên-trái.
5. **Kích thước:** cạnh dài của bounding box (phần fill, không tính viền) chiếm ≥ 87% hộp thiết kế 20 đơn vị, và icon không cầm tay đặt tâm ở `(0, 0)`. Widget vẽ icon đủ lớn để phần hiển thị chiếm ≥ 65% cạnh ô (hotbar 42/54 px, túi đồ 44/56 px, trang bị 33/42 px; `HotbarWidget.IconSize`, `InventoryModalLayout.BaseBagIconSize`/`BaseEquipIconSize`). Toàn bộ fill nằm trong `[-10..10]`; `ItemArtShapeTests` đo và liệt kê những file cũ còn lệch (`s_offTheBox`, chỉ được ngắn đi). Vũ khí/công cụ/giáp ≥ 6 shape, vật liệu/thức ăn ≥ 4 shape.
6. **Không đổi khi vẽ lại:** `itemId`, `id`, `gripX/gripY`, `restAngleDeg`, `worldScale`, `heldVisible` (vũ khí cầm tay: tay nắm tại điểm grip).
7. **Mỗi thứ một dáng:** thỏi, quặng, hạt giống và cuộn kỹ năng phân biệt được khi tô đen (đồng là thỏi đúc mặt trên phẳng và thu hẹp xuống đáy, sắt là hình thang, vàng là ba thỏi xếp chồng, thép là thanh dài vát cạnh; hạt giống mang cây trồng của nó; cuộn mang dấu kỹ năng lồi ra ngoài). Hai file không dùng chung hình học. Hình dáng phải tự nói ra món đồ: `ItemArtShapeTests` tô đen mọi icon đúng như game vẽ và từ chối hai món trùng nhau từ 95% trở lên. Đá quý đếm được bậc khi tô đen: một, hai, ba viên.
8. **Gọn và đọc được:** nhiều nhất 24 shape một file, 12 góc một polygon (`s_overTheLimit` là những file cũ còn vượt, chỉ được ngắn đi). Vòng và dây (`ring`) có một vòng tối `#0F172A` rộng hơn nằm dưới, vì `ring` không có viền.
9. **Đồ rèn:** không vẽ màu cấp rèn vào file. `ForgeSheen` chỉ đổi phần kim loại (saturation < 0.35) theo luminance gốc, nên giữ ba mức rõ ràng: shade < 0.6, nền 0.6–0.87, highlight ≥ 0.87 (`docs/gameplay/enhancement.md` §4).

| Vật liệu | Nền | Highlight | Shadow |
| :--- | :--- | :--- | :--- |
| wood | `#9A6232` | `#D3A278` | `#55361C` |
| iron | `#94A3B8` | `#E1E5EB` | `#52637B` |
| copper | `#D97236` | `#EDBDA1` | `#7D3D18` |
| crystal | `#22D3EE` | `#98EBF7` | `#0B7A8B` |
| demon | `#B91C1C` | `#E96C6C` | `#660F0F` |
| bone | `#E6DCC2` | `#FFFFFF` | `#C1A868` |
| leather | `#8B5A34` | `#CB9A74` | `#4C321D` |
| cloth | `#D9CBB0` | `#FFFFFF` | `#B0925A` |

Icon kỹ năng không nằm ở đây: mỗi loại hoạt ảnh kỹ năng có một bảng 16×16 ô trong `desktop/Carbon.Desktop.Hud/Character/SkillIconPixels.cs` (viền `#0F172A`, ba mức sáng theo hue của kỹ năng, tối đa 60 run).

Ô vật phẩm (`Hud/ItemCells/ItemCell.cs`) không vẽ nền theo tier: độ hiếm là vạch ở chân ô. `tests/desktop/Carbon.Desktop.Tests/ItemArtQualityTests.cs` kiểm tra số shape, độ phủ bounding box và grip/scale so với baseline.
