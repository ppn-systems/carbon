# ADR-103: Trồng trọt

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-015](ADR-015-survival-needs-persistence.md), [ADR-046](ADR-046-construction-upgrades.md), [ADR-091](ADR-091-weather-with-gameplay-effect.md)
- **Amended by**: [ADR-113](ADR-113-farm-plots-in-a-defence-battle.md) — plots broken in a defence battle keep their crop; [ADR-125](ADR-125-sprinklers-and-bedroom-rest.md) — sprinklers water plots; [ADR-138](ADR-138-one-hero-one-connection.md) — a journey is told even when its save fails, and entry refuses a record older than the one waiting
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amended**: 2026-12-26, [ADR-175](ADR-175-what-a-server-keeps-and-how-it-ends.md) D7: the transaction of D9 carries the bounty boards too and is not the farm's.

## Context

Đã có lúa mì và nấu ăn nhưng nông sản chỉ mua hoặc nhặt được. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Luống đất.** Công trình `FarmPlot = 49`, dựng bằng búa thợ, chỉ trên đất trồng được ở Overworld. Quyền thao tác giống quyền xây dựng và rương. Mỗi nhân vật tối đa **64** luống.
- **D2 — Dụng cụ.** Bình tưới (mã 406, đổ đầy ở ô nước, 20 lượt) và cuốc (407, dọn cây khô hoặc đổi cây).
- **D3 — Sáu cây.** Lúa mì, cà rốt, khoai tây, cà chua, bí ngô, hoa trăng (nguyên liệu thuốc). Hạt giống mã 408–413, nông sản mới 414–418; lúa mì dùng mã 126 đang có. Thời gian lớn 20, 25, 30, 40, 60 và 90 phút thật.
- **D4 — Nước.** Một lần tưới đủ **30 phút**. Đất khô thì cây ngừng lớn, không chết. Mưa và giông tưới luống ngoài trời. Cây lớn cả khi chủ offline hoặc khu đất không có ai.
- **D5 — Tính theo thời gian.** Trạng thái suy từ mốc thời gian UTC đã lưu và lịch mưa, không mô phỏng từng tick.
- **D6 — Thu hoạch.** 2–4 nông sản và 1 hạt, cơ hội 15 % thêm 1 hạt, tung bằng khóa bí mật. Hạt mua ở thương nhân lương thực hoặc nhặt khi cắt cỏ.
- **D7 — Dùng vào việc gì.** Ít nhất 6 công thức nấu ăn và 1 thuốc mới, mã 207–214. Bán nông sản của 64 luống trồng liên tục không quá **40 %** vàng săn quái cùng thời gian.
- **D8 — Gói tin.** C2S `FarmAction` (`0x110D`: gieo, tưới, thu, dọn). S2C `FarmPlotSync` (`0x1138`: các luống của một vùng hoặc một luống vừa đổi). `resources/config/farming.json` đồng bộ cho client, trừ tỉ lệ. `WireProtocol.Version` giữ **1**.
- **D9 — Lưu trữ (migration `0040_farm_plots`).** World, ô, chủ, cây, lúc gieo, thời gian lớn đã tích, nước còn tới. Luống bị phá thì bản ghi mất theo trong cùng lần lưu.

## Alternatives considered

- **Để trạng thái cây trong chunk delta.** Bỏ: mỗi lần tưới sẽ ghi lại cả chunk.
- **Cây chết khi thiếu nước.** Bỏ: phạt người không online hằng ngày.

## Consequences

- Thức ăn thôi khan hiếm; mức hồi của món mới không được vượt món cùng bậc đang có.
