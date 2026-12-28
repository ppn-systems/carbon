# ADR-202: Quy tắc riêng của thế giới một người chơi

- **Date**: 2026-12-28
- **Status**: Accepted (by delegation of the owner, prompt 374)
- **Scope**: `engine/`, `server/`, `desktop/`, `resources/`, `tools/`, `tests/`, `docs/`

## Context

Thế giới mới chỉ hỏi tên, hạt giống, sinh tồn hay sáng tạo, và gian lận. Không có hệ số hay độ khó ở đâu cả. Người chơi
một mình không chỉnh được thế giới của mình cho dễ hơn hay khắc nghiệt hơn.

## Decision

- **D1 — Một đối tượng.** `WorldRules` (bất biến, trong `engine/Carbon.Economy/Rules/`) giữ các giá trị được phép.
  `world.ini` giữ nó, launcher giao cho host qua `CARBON_SINGLEPLAYER_<KEY>`, host từ chối từ không có trong danh sách.
  Không có quy tắc, và trên mọi server, mọi thứ như cũ.
- **D2 — Nơi tác động.** Quy tắc nào là con số của một tài liệu config thì tài liệu được đổi một lần
  (`RuledDocuments.Apply`, qua tham số `rewrite` của `GameConfigStore`), sau overlay của mod, trước khi biên dịch và gửi,
  cả khi reload; client và server đọc cùng một số. Còn lại chỉ một nơi áp dụng: `PowerAwardService` (SM và TN) và
  `SeasonSwitch` (lễ hội).
- **D3 — Độ khó.** `relaxed`, `standard`, `harsh`; hệ số ở `DifficultyNumbers`: mất vàng khi chết 0 / 1 / 1,5; đói
  0,5 / 1 / 1; đồ ăn để được 2 / 1 / 1; sát thương quái 0,7 / 1 / 1,35; máu quái 1 / 1 / 1,3; quái ban đêm 1 / 1 / 1,3;
  tỉ lệ đồ hiếm trở lên 1 / 1 / 1,25.
  - Máu và sát thương quái là khối `toughness` mà quy tắc ghi vào `monsters.json`, áp lúc quái sinh ra. Phần thưởng hạ
    quái tính theo máu không có `toughness`, nên quái dai hơn không trả nhiều hơn; kinh nghiệm World Boss cũng vậy.
  - Tỉ lệ đồ hiếm: quy tắc ghi `rareSharePercent` và đánh dấu `rare` cho mục `rare`, `epic`, `legendary` trong
    `loot.json`. Một lần hạ quái chỉ xét các mục hợp cấp của nó, nên `LootRoller` nâng phần của mục được đánh dấu trong số
    đó lên đúng 1,25 lần (nhiều nhất là toàn bộ), không cấp phát. Khi không nâng, mọi lần quay như cũ. Cơ hội của món đặc
    trưng (`signature`) được nhân ngay trong tài liệu. Tỉ lệ vẫn chỉ ở server.
- **D4 — Tốc độ.** SM và TN ×1, ×2, ×5; lớn (cây trồng, cây rừng, bụi) ×1, ×2, ×4; luyện kỹ năng ×1, ×2, ×5. Cái gì cửa
  sổ hứa là cái được trả: `quests.json:xp` được nhân ngay trong tài liệu và không nhân lần nữa khi trả. Lệnh cấp và hoàn
  trả không được nhân. Thời gian cây lớn tính bằng phút nguyên, ít nhất một phút.
  - Tốc độ luyện chỉ chia thời lượng. Số giây một lần hạ quái trừ vào lần luyện đang chạy
    (`progression.json:skillTraining.singleplayerKillSeconds`) giữ nguyên như trong tệp.
- **D5 — Lễ hội.** `calendar` (mặc định), một trong năm lễ hội, hoặc `none`. Giữ từ lúc thế giới khởi động đến khi lệnh
  đổi, không cần gian lận, không đụng thế giới khác.
- **D6 — Trang.** Form giữ nguyên kích thước, thêm một nút "Quy tắc thế giới" với tóm tắt vài chữ bên dưới; nút mở trang
  riêng, mỗi quy tắc một bộ chọn và một câu nói giá trị đang chọn làm gì. Đổi sau được từ "Sửa", có hiệu lực từ lần mở
  sau. Hàng của thế giới hiện điều khác bình thường.
- **D7 — Tài liệu.** [world-rules.md](../gameplay/world-rules.md). Công cụ cân bằng vẫn đánh giá "Chuẩn".

- **D8 — Chọn một lần.** `Difficulty.OneLife` (`one_life`) dùng con số của `harsh`, chỉ chọn lúc tạo thế giới và không
  đổi được theo chiều nào (`WorldRules.CanBecome`). Gian lận và sáng tạo luôn tắt: form, `world.ini`, menu trong game,
  biến môi trường của host và kênh điều khiển đều từ chối.
- **D9 — Cái chết.** Là cái chết làm mất vàng (`PlayerDeath.KillPlayerLocked` sau `FallSettlement`). Ngã trong rift, tháp
  hay đấu tay đôi không tính. Không hồi sinh bằng cách nào.
- **D10 — Giữ được.** Sự kết thúc thuộc về nhân vật (`characters.life_ended_day`, ghi một lần). Thứ tự khi chết:
  1. ghi `life_ended_day` và máu 0 xuống cơ sở dữ liệu, đồng bộ trên tick;
  2. đặt thân xác xuống, rơi vàng, soạn thông báo chết;
  3. đánh dấu nhân vật cần lưu và chuyển thành người ngắm;
  4. gói tin mới được gửi đi sau tick.

  Lần lưu thường chạy sau hay mang dữ liệu cũ không xóa được ngày kết thúc và không trả lại máu. Không tăng số phiên bản schema (lời chủ dự án: chưa tăng số nào).
- **D11 — Ngắm lại.** Là trạng thái của người chơi (`PlayerState.IsSpectator`), không phải sáng tạo. `PlayerRegistry` chỉ
  duyệt người còn sống; chỗ nào cần cả người ngắm (lưu, gửi môi trường, chat, thoát) gọi `Everyone`. Người ngắm không có
  trong tầm nhìn của ai và không đánh thức quái. Mọi lệnh đi qua một chỗ, `SpectatorGate`; `SpectatorCommands` liệt kê
  từng opcode là cho phép hay từ chối, và một test giữ cho không lệnh nào thiếu trong danh sách.
- **D12 — Danh sách.** Khi nhân vật của chủ thế giới kết thúc, host ghi `end.ini` (ngày, cảnh giới) cạnh `world.db`; danh
  sách đọc tệp đó. Cơ sở dữ liệu vẫn là nguồn đúng: mỗi lần mở, host viết lại hoặc xóa tệp theo nó. Khách chết không
  đánh dấu thế giới.

## Alternatives considered

- **Hệ số riêng ở từng hệ thống.** Client tự tính thời gian luyện, giá bỏ qua, cây lớn và độ tươi từ tài liệu đồng bộ;
  hệ số chỉ ở server làm cửa sổ nói sai, và một hệ số áp lúc khởi động bị mất khi reload.
- **Thanh trượt số tự do.** Không kiểm chứng được cân bằng; ngoài phạm vi.
- **Quy tắc cho server.** Ngoài phạm vi.

## Consequences

- `world.ini` có thêm năm khóa; một từ lạ làm thế giới không hiện trong danh sách thay vì chạy sai quy tắc.
- Tài liệu config mà quy tắc đổi được viết lại dạng JSON, nên hash manifest khác với thế giới chuẩn; client tải như mọi
  thay đổi config.
- Một lần ghi đồng bộ trên tick khi một đời kết thúc. Chấp nhận: mỗi nhân vật chỉ một lần, và chỉ ở thế giới một người
  chơi.
- Xóa `end.ini` không trả lại mạng; chỉ một bản sao lưu cơ sở dữ liệu của người chơi làm được.
- Người ngắm vẫn chat được; chat không thay đổi thế giới.
