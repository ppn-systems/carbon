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

## 2. Cấu Trúc Thư Mục Gói Mod

```text
mods/
  my_mod/                     # hoặc my_mod.zip / my_mod.cpack
    mod.json                  # tệp khai báo bắt buộc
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
- File nén `.zip` / `.cpack` bị kiểm tra chặn path traversal (zip-slip), giới hạn `32 MiB` giải nén, tối đa `512` mục và chỉ cho phép phần mở rộng an toàn (`.json`, `.ini`, `.ogg`, `.png`, `.txt`, `.md`).
- Thứ tự tải tự động sắp xếp topo theo `dependencies`, ưu tiên `loadOrder` và `id` (mod tải sau ghi đè mod trước).

## 3. Tầng 1 — Gói Dữ Liệu Gameplay (`config/*.json`)

Các tệp trong `config/` được trộn (merge) tự động lên dữ liệu gốc `resources/config/*.json`:

- **Object**: hợp nhất đệ quy từng trường; đặt `null` để xóa trường, `"$replace": true` để thay thế toàn bộ object.
- **Mảng có khóa** (`items`, `skills`, `recipes`, `monsters`, `tables`, `effects`, `npcs`, `worlds`, `spawnTables`, `waterSpawnTables`, `structures`, mảng gốc `food`): cập nhật đúng phần tử trùng khóa (`id`/`code`, `key`, `archetypeId`, `biome`, `monster`, `itemId`) hoặc thêm mới; đặt `"$remove": true` để xóa phần tử.
- **Nối mảng**: dùng `{"$append": [...]}` để thêm phần tử vào mảng có sẵn.
- Client tự đồng bộ snapshot mới nhất từ server nên không bao giờ lệch dữ liệu.

## 4. Tầng 2 — Gói Tài Nguyên Client (`assets/*`)

- **Vector Art (`assets/art/`)**: cung cấp `catalog.cvg.json` và file `.cvg.json` cho vật phẩm/quái/NPC mới (ví dụ ID `9101`) hoặc thay hình gốc.
- **Ngôn ngữ (`assets/localization/<lang>.ini`)**: thêm hoặc ghi đè khóa bản địa hóa cho từng ngôn ngữ (`en.ini`, `vi.ini`).
- **Âm thanh (`assets/audio/`)**: `audio.json` gộp cue theo `id`, file `.ogg` ưu tiên lấy từ mod có thứ tự cao hơn.
- **Hiệu ứng VFX (`assets/vfx/`)**: ghi đè hoặc bổ sung sprite sheet và thông số clip trong `vfx.json`.

## 5. Tầng 3 — Kịch Bản Sự Kiện Sandbox (`scripts/*.script.json`)

- **Sự kiện**: `on_world_start`, `on_player_join`, `on_command`, `on_monster_killed`, `on_night_start`, `on_blood_moon_start`.
- **Điều kiện**: `minLevel`, `worldId`, `isNight`, `isBloodMoon`, `monsterId`, `chance`.
- **Hành động**: `announce`, `reply`, `grant_item`, `grant_gold`, `grant_xp`, `apply_effect`, `summon_monster`, `set_weather`, `set_night_event`.
- **An toàn**: mod không thể chiếm quyền lệnh hệ thống có sẵn (như `/op`, `/ban`, `/stop`), và mỗi lần kích hoạt sự kiện bị giới hạn tối đa `64` bước thực thi.
- Gõ `/mods` trong chat để xem các mod đang chạy và `/reload` để tải lại cấu hình.
