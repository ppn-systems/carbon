# Hướng Dẫn Tạo Mod Cộng Đồng Carbon

Carbon hỗ trợ hệ thống mod 3 tầng an toàn tuyệt đối với Native AOT (không nạp DLL ngoài, không cần trình biên dịch C# khi chạy).
Xem thêm chi tiết kiến trúc tại [ADR-069](../adr/ADR-069-community-modding-platform.md) và gói mod mẫu tại [`examples/mods/crimson_relics/`](../../examples/mods/crimson_relics/).

## 1. Cài Đặt Mod

Đặt thư mục mod hoặc gói nén `.zip` / `.cpack` vào thư mục `mods/`:

- **Dedicated server**: tự động dò `<app>/mods`, `./mods`, `<repo>/mods`, hoặc chỉ định bằng `CARBON_MODS_DIR=/duong/dan/mods` hay `--mods-dir /duong/dan/mods`.
- **Desktop client & chơi đơn**: tự động dò `<app>/mods`, `./mods`, hoặc chỉ định qua `CARBON_MODS_DIR` (tự động truyền sang tiến trình server nội bộ).
- **Tắt mod không cần xóa**: tạo tệp `mods/mods.json`:

```json
{
  "disabledMods": ["id_mod_muon_tat"]
}
```

  Một pack được bật khi nó không nằm trong `disabledMods` và `mod.json` để nó bật, hoặc `loadOrder` có tên nó. Vậy một pack phát hành với `"enabled": false` được bật bằng cách ghi tên vào `loadOrder`; đó là việc trang Mods làm khi người chơi chọn nó, và là việc quản trị server tự làm bằng tay.

## 2. Cấu Trúc Thư Mục Gói Mod

```text
mods/
  my_mod/                     # hoặc my_mod.zip / my_mod.cpack
    mod.json                  # tệp khai báo bắt buộc
    pack.png                  # (tùy chọn) biểu tượng 64x64 RGBA PNG (<= 256 KiB)
    config/                   # Tầng 1: dữ liệu gameplay (máy chủ đồng bộ xuống client)
      items.json
      food.json
      recipes.json
      repair.json
      monsters.json
      spawning.json
      loot.json
      status_effects.json
      skills.json
      npcs.json
      worlds.json
    assets/                   # Tầng 2: gói tài nguyên hình ảnh, âm thanh, VFX, ngôn ngữ
      art/
        catalog.cvg.json
        items/*.cvg.json
        mounts/catalog.cvg.json
        mounts/*.cvg.json
        boats/catalog.cvg.json
        boats/*.cvg.json
      audio/
        audio.json
        sfx/*.ogg
      vfx/
        vfx.json
        sheets/*.png
      localization/
        en.ini
        vi.ini
    scripts/                  # Tầng 3: kịch bản sự kiện / lệnh khai báo trong sandbox
      *.script.json
```

### Khai báo `mod.json`

```json
{
  "id": "my_mod",
  "name": "Mod Của Tôi",
  "version": "1.0.0",
  "carbonApiVersion": "1.0",
  "authors": ["Tên Tác Giả"],
  "description": "Mô tả ngắn hiển thị trong lệnh /mods",
  "loadOrder": 100,
  "dependencies": [],
  "enabled": true
}
```

- `id` chỉ dùng ký tự `[a-z0-9_]` dài `2..48` ký tự.
- `pack.png` (tùy chọn) hiển thị làm biểu tượng riêng của gói mod trên màn hình **Mod & Gói tài nguyên** (nên dùng PNG 64×64, tối đa `256 KiB`; nếu không có sẽ dùng biểu tượng khối lập phương mặc định).
- File nén `.zip` / `.cpack` bị kiểm tra chặn path traversal (zip-slip), giới hạn `32 MiB` giải nén, tối đa `512` mục và chỉ cho phép phần mở rộng an toàn (`.json`, `.ini`, `.ogg`, `.png`, `.txt`, `.md`).
- Thứ tự tải tự động sắp xếp topo theo `dependencies`, ưu tiên `loadOrder` và `id` (mod tải sau ghi đè mod trước). Nếu thiếu `dependencies` hoặc lệch `carbonApiVersion`, card mod trong Settings sẽ hiện cảnh báo màu hổ phách.

## 3. Tầng 1 — Gói Dữ Liệu Gameplay (`config/*.json`)

Các tệp trong `config/` được trộn (merge) tự động lên dữ liệu gốc `resources/config/*.json` bằng `ConfigJsonMerger`:

- **Object**: hợp nhất đệ quy từng trường; đặt `null` để xóa trường, `"$replace": true` để thay thế toàn bộ object.
- **Mảng có khóa**: phần tử trùng khóa được sửa tại chỗ, khóa mới được thêm vào cuối, và `{"<khóa>": ..., "$remove": true}` xóa phần tử. Các khóa:
  - `id`: `items`, `skills`, `recipes`, `races`, `monsters`, `tables` của loot, `profiles` của thương nhân, `families`, `enchants`, `structures`, `wedges` của vòng quay (`code` trong `lucky_wheel_odds.json`);
  - `itemId`: mảng `food`; `item`: `fuels` trong công thức; `monster`: `landBossLairs` và `entries` của bảng sinh quái;
  - `key`: `effects` trạng thái; cặp `monster` và `effect`: `monsterProcs`;
  - `archetypeId`: `npcs`; `worldId`: `worlds`; `biome`: `spawnTables`; `tier`: `waterSpawnTables`.
- **Mọi mảng khác được nối thêm** vào mảng của game gốc, kể cả `ingredients` của công thức hay `entries` của thương nhân. Muốn thay cả mảng, đặt `"$replace": true` trong object chứa nó và viết lại toàn bộ object đó, ví dụ cả công thức.
- **`npcs.json` chỉ sửa người đã có** (tên, cấp, bán kính, khả năng). Nó không đặt thêm người mới: `archetypeId` thêm vào không xuất hiện ở đâu trong thế giới.
- **Nối mảng**: dùng `{"$append": [...]}` để thêm phần tử vào mảng có sẵn.
- **Trong mảng không được có `null`**, và chỗ cần giá trị cũng vậy: tệp bị từ chối. `null` dùng để xóa khóa (ở trên) là trường hợp duy nhất.
- **`roles.json` là của riêng người vận hành máy chủ**: overlay của nó bị bỏ qua, và log máy chủ ghi lại điều đó.
- Các tài liệu server đồng bộ được (như `items.json`, `food.json`, `recipes.json`, `status_effects.json`, `skills.json`, `npcs.json`, `worlds.json`) tự đồng bộ xuống client đang kết nối nên không bao giờ lệch dữ liệu.
- **ID kỹ năng**: kỹ năng chủ động (mọi `effectKind` trừ nội tại, `6`) phải có id từ `1` đến `109`, là dải mà lệnh thi triển gửi được. Kỹ năng gốc dùng các số nhỏ, nên hãy đánh số kỹ năng của mod từ `109` trở xuống. `skills.json` có id cao hơn sẽ không nạp được, và lỗi nêu tên kỹ năng.

## 4. Tầng 2 — Gói Tài Nguyên Client (`assets/*`)

- **Vector Art (`assets/art/`)**: cung cấp `catalog.cvg.json` và file `.cvg.json` cho vật phẩm/quái/NPC mới (ví dụ ID `9101`) hoặc thay hình gốc.
  Rig của quái phải khai cách xuất hiện: `"arrival": "rise" | "leap" | "gather" | "burn"` (thêm `"flies": true` cho loài bay, cú nhảy của nó đáp từ trên xuống). Thiếu hoặc sai từ thì gói bị từ chối, kèm tên file.
  Rig người chơi và quái còn phải khai dáng người: `"build": "person" | "giant" | "beast" | "crawler" | "flyer" | "swimmer" | "ooze"`; từ đó rig nhận cách nhấc bước, xoay người, động tác nhỏ, tư thế trúng đòn, ngã và tâm trạng (`hurt_front`, `hurt_back`, `fallen_front`, `fallen_back`, `notice`, `give_up`, `weary`, `glad`) từ hình gốc (ADR-179). Clip cùng tên trong rig sẽ thay clip của build; clip `hurt` của rig không còn được đọc. Thiếu hoặc sai từ thì gói bị từ chối, kèm tên file.
- **Ngôn ngữ (`assets/localization/<lang>.ini`)**: thêm hoặc ghi đè khóa bản địa hóa cho từng ngôn ngữ (`en.ini`, `vi.ini`).
- **Âm thanh (`assets/audio/`)**: `audio.json` gộp cue theo `id`, file `.ogg` ưu tiên lấy từ mod có thứ tự cao hơn.
- **Hiệu ứng VFX (`assets/vfx/`)**: ghi đè hoặc bổ sung sprite sheet và thông số clip trong `vfx.json`.

### Thêm một thú cưỡi

Thú cưỡi gồm một vật phẩm và hình một con vật; không phải sửa code.

1. Trong `config/items.json`, thêm một vật phẩm có `mountSpeed` từ `1` đến `3` (đi bộ là `1`).
2. Viết `assets/art/mounts/catalog.cvg.json` với một mục. Gói mod có thể chỉ có catalogue này, và `itemId` đã có trong game sẽ thay con vật đó.

```json
{
  "schemaVersion": 1,
  "mounts": [
    {
      "itemId": 9201,
      "id": "red_horse",
      "title": "Ngựa Đỏ",
      "accentColor": "#8B2D2D",
      "file": "mounts/red_horse.cvg.json",
      "frontFile": "mounts/red_horse_front.cvg.json",
      "seat": { "south": { "x": 0, "y": -22 }, "side": { "x": 0, "y": -22 }, "north": { "x": 0, "y": -22 } },
      "shadowRadius": 13
    }
  ]
}
```

3. Vẽ hai rig. `file` được vẽ trước người cưỡi, `frontFile` vẽ sau (nhìn ngang là cổ, bờm và đầu; nhìn trước là ngực, cổ và đầu; nhìn sau là mông và đuôi).
   - `frontFile` ghi `file` vào `animationsFrom`, và cả hai có cùng `bonePivots`.
   - `file` có các clip `idle`, `walk`, `run` và `rest` (gặm cỏ hoặc thở dốc); thú thiếu `idle`, `walk` hoặc `run` bị từ chối. `walk` và `run` có `strideLength`; `run` cho chân chạm đất ở 0, 0.12, 0.30 và 0.42 của chu kỳ (cặp sau rồi cặp trước).
   - `seat` là điểm hông người cưỡi tựa vào, theo từng góc nhìn, ở phía trên chân con vật (`y` nhỏ hơn 0).
   - Bone: `legLeft`, `legRight` (chân sau), `armBack`, `armFront` (chân trước), `body`, `head`, `tail`, `headgear` (tai), `aura` (mắt), `cape` (lưỡi).
   - Mọi đa giác phải lồi. Con vật có sẵn dùng tối đa 26 hình khi nhìn ngang, tính cả hai rig.

`resources/art/mounts/` chứa ngựa, sói và hươu có sẵn để sao chép.

### Thêm một chiếc thuyền

Thuyền gồm một vật phẩm và hình một thân thuyền; không phải sửa code.

1. Trong `config/items.json`, thêm một vật phẩm có `boatSpeed` lớn hơn `0` (đi bộ là `1`; hai thuyền có sẵn là `1.2` và `1.6`).
2. Viết `assets/art/boats/catalog.cvg.json` với một mục trong `boats`. Mỗi mục có các trường của thú cưỡi (`itemId`, `id`, `title`, `accentColor`, `file`, `frontFile`, `seat`, `shadowRadius`) và thêm:
   - `drive`: `oars` (chèo) hoặc `sail` (buồm);
   - `length` và `beam` theo đơn vị thế giới, quyết định kích thước vệt nước và ánh sáng quanh thân;
   - với `oars`, `blades`: điểm mái chèo rời mặt nước, theo từng góc nhìn (`side`, `south`, `north`).
3. Vẽ hai rig như thú cưỡi. Với `oars`, `file` có các clip `row_side`, `row_front` và `row_back`; với `sail` có clip `fill`, từ buồm chùng đến buồm căng.

Vật phẩm có `boatSpeed` mà không có mục vẫn nổi trên nước nhưng không được vẽ thuyền. Mục trỏ tới file thiếu hoặc thiếu clip bị từ chối, cả gói mod cũng vậy. `resources/art/boats/` chứa hai thuyền có sẵn để sao chép.

Hình vật phẩm có thể thêm `iconShapes`, chỉ vẽ trong icon; `heldRest: "rod"` cho vật phẩm được mang như cần câu.

## 5. Tầng 3 — Kịch Bản Sự Kiện Sandbox (`scripts/*.script.json`)

- **Sự kiện**: `on_world_start`, `on_player_join`, `on_command`, `on_monster_killed`, `on_night_start`, `on_blood_moon_start`.
- **Điều kiện**: `minLevel`, `worldId`, `isNight`, `isBloodMoon`, `monsterId`, `chance`. `monsterId` là `id` của quái trong `monsters.json` (`frost_wolf`), không phải bảng loot của nó.
- **Hành động**: `announce`, `reply`, `grant_item`, `grant_gold`, `grant_xp`, `apply_effect`, `summon_monster`, `set_weather`, `set_night_event`.
- **An toàn**: mod không thể chiếm quyền lệnh hệ thống có sẵn (như `/op`, `/ban`, `/stop`), và mỗi lần kích hoạt sự kiện bị giới hạn tối đa `64` bước thực thi.
- **Mỗi lệnh thuộc về một mod.** Hai mod khai báo cùng một tên lệnh sẽ bị từ chối khi nạp, kèm tên cả hai.
- **Mỗi rule một quyền.** `requiredPermission` được hỏi cho từng rule `on_command` khi lệnh chạy; rule không ghi quyền dành cho bất kỳ ai được dùng `/mods`. Rule mà người gọi không được chạy bị bỏ qua, và lệnh chỉ bị từ chối khi không còn rule nào. Lệnh hiện trong danh sách của người được chạy ít nhất một rule.
- **Không đoán trước được `chance`**: kết quả được tung từ khóa bí mật của máy chủ, và hai sự kiện giống hệt nhau vẫn tung riêng.
- Gõ `/mods` trong chat để xem các mod đang chạy và `/reload` để nhận config, script và gói tài nguyên đã sửa. `/reload` nhận tất cả hoặc không nhận gì: tệp hay script hỏng được nêu tên trong câu trả lời và máy chủ giữ nguyên dữ liệu cũ. Các tệp cần khởi động lại được liệt kê trong [server settings](../technical/server-settings.md#reloading-the-config-while-the-server-runs).

## 6. Đồng Bộ Resource Pack Server → Client & Quản Lý Trong Game

- Khi đăng nhập máy chủ (hoặc admin chạy `/reload`), server tự quét `assets/{art,audio,vfx,localization}`, gửi `ModAssetManifestChangedEvent` để client chỉ tải các tệp còn thiếu về `cache/server-packs/<hash>` (có thanh tiến trình trực tiếp), nạp tạm cho phiên chơi và tự gỡ khi ngắt kết nối (xem [ADR-071](../adr/ADR-071-mod-asset-sync-hot-reload-and-client-settings.md)).
- Người chơi có thể bật/tắt và sắp xếp mức độ ưu tiên gói cục bộ bằng màn hình **Mod & Gói tài nguyên** 2 cột (khả dụng ↔ đang dùng) ngay trong **Tùy chọn** hoặc menu tạm dừng.

## 7. Công Cụ Đóng Gói & Kiểm Tra (`Carbon.ModTool`)

Kiểm tra cấu trúc gói mod hoặc đóng gói thành `.cpack` (tự kiểm tra giải nén sandbox trước khi xuất file):

```bash
dotnet run --project tools/mod-tool/Carbon.ModTool -- validate mods/my_mod
dotnet run --project tools/mod-tool/Carbon.ModTool -- pack mods/my_mod --out dist/my_mod-1.0.0.cpack
```
