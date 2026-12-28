# ADR-200: Thế giới giữ giờ của nó

- **Date**: 2026-12-28
- **Status**: Accepted (by delegation of the owner, prompt 372)
- **Scope**: `engine/`, `server/`, `tests/`, `docs/`
- **Amends**: [ADR-068](ADR-068-lunar-cycle-night-darkness-and-blood-moon.md) (D4: trí nhớ của Huyết Nguyệt), [ADR-091](ADR-091-weather-with-gameplay-effect.md) (D2: thời tiết khi quay lại)
- **Amended by**: [ADR-203](ADR-203-friends-on-the-same-network.md) (D5: ngủ cùng nhau trong world đã mở cho bạn bè)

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

- **D5 — Ai và khi nào.** D5 đến D10 nói về việc ngủ một mình, ở world chơi một mình và không có ai khác: đang nằm trên giường còn nguyên, từ 19:00 đến
  05:00, không có Huyết Nguyệt hay lời cảnh báo của nó, thời gian không đóng băng, không có gì đang săn mình. Server
  nói cho client biết từng trạng thái (`NightSleepChangedEvent`), chỉ khi nó đổi; client hiện nút "Ngủ tới sáng" với
  phím tương tác, hoặc một dòng nói vì sao không. Trong phần này server không đề nghị và từ chối yêu cầu.
- **D6 — Yêu cầu** là `SleepUntilDawn` (ADR-191), một gói một việc, trả lời bằng `MutationResult`.
- **D7 — Đêm trôi qua.** Server chờ một giây trong trạng thái `Dozing` (màn hình tối dần), rồi mới cho đồng hồ của mọi
  world đi tới 06:00 kế tiếp của chính world đó. World đang đóng băng không đổi. Đứng dậy hay bị săn trong lúc đó thì
  đêm hỏng (`Broken`) và không gì bị bỏ qua. Reduce Motion dùng một lần mờ ngắn.
- **D8 — Người chơi** tỉnh dậy đứng, máu, mana, stamina và nghỉ ngơi đầy, có hiệu ứng Rested. Đói giảm và đồ ăn trong
  túi già đi theo thời gian ngủ, ở mức của người đang ngủ; không mất máu vì đói trong lúc ngủ.
- **D9 — World** nhận đúng thời gian của người ngủ ở những chỗ thời gian là việc: lò nấu, cây và đồ vật mọc lại (vẫn
  không mọc trước mắt), hiệu ứng trôi đi (không nhịp sát thương nào nổ trong đó), ruộng lớn khi còn nước của chính nó
  hay được tưới tự động. Mưa không được tính, vì lịch mưa theo giờ thực (D3). Tick không đổi, nên mọi deadline khác
  (huấn luyện, thương nhân, mỏ, trùm thế giới) không dời.
- **D10 — Một chủ.** `WorldNight` giữ độ dài đêm và nói với từng tính năng "đã trôi qua chừng này"; mỗi tính năng tự áp
  dụng bằng luật của nó trong `engine/`. Không tính năng nào chạy từng tick.

Quái chỉ ra ban đêm ở gần giường được xử lý như mọi bình minh: con nào rảnh và không ai thấy thì biến mất.

## Alternatives considered

- **Chạy từng tick của cả đêm**: hơn sáu nghìn tick trong một lần, và mỗi hệ thống phải chịu được việc đó.
- **Tua tick**: dời mọi deadline đếm theo tick, kể cả những thứ theo thời gian thực.
- **Tua tick khi khôi phục**: làm lệch mọi deadline và epoch của các lần gieo bí mật.
- **Cột trong `world_settings`**: bảng đó ghi một lần và được so khớp lúc khởi động.
- **Chỉ giữ giờ, không giữ trí nhớ Huyết Nguyệt**: sau mười hai ngày, mỗi lần nạp world sẽ ép ra một Huyết Nguyệt.
- **Lịch thời tiết theo đồng hồ world**: cây trồng tính lại mưa cho bất kỳ lúc nào trong quá khứ bằng giờ thực.

## Consequences

- Schema đổi: database của bản cũ bị từ chối (ADR-119).
- Thoát game giữa Huyết Nguyệt không còn kết thúc nó.
- Pha trăng do `/moon` ép không được giữ.
- Đêm ngủ qua ngắn nhất là một giờ, dài nhất mười một giờ game (275 giây thực), nên không đáng để lạm dụng.
