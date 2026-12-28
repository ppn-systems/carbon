# ADR-200: Thế giới giữ giờ của nó

- **Date**: 2026-12-28
- **Status**: Accepted (by delegation of the owner, prompt 372)
- **Scope**: `engine/`, `server/`, `tests/`, `docs/`
- **Amends**: [ADR-068](ADR-068-lunar-cycle-night-darkness-and-blood-moon.md) (D4: trí nhớ của Huyết Nguyệt), [ADR-091](ADR-091-weather-with-gameplay-effect.md) (D2: thời tiết khi quay lại)

## Context

Mỗi lần host khởi động đều bắt đầu ở ngày 1 lúc 10:00, với world chơi một mình lẫn server: tick đếm từ 0, offset cũng
vậy, và không bảng nào giữ giờ. Thoát game là hết Huyết Nguyệt, và trí nhớ của nó (lần gần nhất, lần đã hẹn) cũng mất.

## Decision

- **D1 — Giữ gì.** Mỗi world của host một hàng trong bảng `world_clocks` (schema lên một số): thời gian đồng hồ đã chạy
  kể từ ngày 1 (mili giây thực, từ đó ra giờ và ngày), đang đóng băng hay không và ở giờ nào, ngày âm lịch đã xét, đã
  hẹn và lần Huyết Nguyệt gần nhất, lời cảnh báo do operator gọi, sự kiện đêm và pha của nó, thời tiết và số giây còn
  lại. Arena cũng được giữ như mọi world: chúng có đồng hồ riêng, và không cần một danh sách world "có ngày".
- **D2 — Khi nào.** Cùng lần lưu định kỳ và lần lưu cuối. Không theo tick. Crash mất nhiều nhất một quãng giữa hai lần
  lưu. Khi khôi phục, chỉ offset đổi; tick không đổi, vì deadline và epoch của các lần gieo bí mật đếm theo tick.
  Đêm đang diễn ra được tiếp nối, không phát lại sự kiện "đêm bắt đầu" hay "Huyết Nguyệt bắt đầu" cho mod.
- **D3 — Thời tiết.** Lịch thời tiết vẫn chạy theo giờ thực, vì cây trồng đếm mưa của nó (`ScheduleRains` luôn theo
  lịch). Thời tiết lúc rời đi được giữ đúng số giây còn lại sau khi quay lại, như `/weather`, rồi lịch tiếp tục.
- **D4 — Lần đầu.** World chưa có hàng bắt đầu ở ngày 1 lúc 10:00. Giờ bắt đầu của debug
  (`CARBON_DEBUG_START_HOUR`) vẫn thắng, trên ngày đã lưu.

Phần ngủ tới sáng (D5 trở đi) được viết thêm vào ADR này cùng phần 2 của prompt 372.

## Alternatives considered

- **Tua tick khi khôi phục**: làm lệch mọi deadline và epoch của các lần gieo bí mật.
- **Cột trong `world_settings`**: bảng đó ghi một lần và được so khớp lúc khởi động.
- **Chỉ giữ giờ, không giữ trí nhớ Huyết Nguyệt**: sau mười hai ngày, mỗi lần nạp world sẽ ép ra một Huyết Nguyệt.
- **Lịch thời tiết theo đồng hồ world**: cây trồng tính lại mưa cho bất kỳ lúc nào trong quá khứ bằng giờ thực.

## Consequences

- Schema đổi: database của bản cũ bị từ chối (ADR-119).
- Thoát game giữa Huyết Nguyệt không còn kết thúc nó.
- Pha trăng do `/moon` ép không được giữ.
