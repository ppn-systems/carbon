# ADR-091: Thời tiết tự đổi và ảnh hưởng lối chơi

- **Date**: 2026-12-23
- **Status**: Accepted
- **Scope**: `engine/`, `server/`, `desktop/`, `resources/config/`, `resources/localization/`

## Context

Mưa và giông đã có hình ảnh và gói đồng bộ, nhưng chỉ đổi khi quản trị viên gõ `/weather`, và không ảnh hưởng gì tới người chơi. Chủ dự án chọn làm thời tiết có tác dụng và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Tự đổi.** Ở Overworld, cứ **10 phút** thực server chọn lại: trời quang 65 %, mưa 25 %, giông 10 %. Giông luôn có ít nhất một khoảng mưa hoặc quang trước đó. Skyhaven và hang động luôn quang.
- **D2 — Không đoán trước được.** Chọn bằng khóa bí mật ([ADR-026](ADR-026-server-secret-gameplay-entropy.md)), domain `GameplayDomain.Weather`. Lệnh `/weather` thắng cho tới hết khoảng hiện tại.
- **D3 — Mưa.** Ở ngoài trời: thời gian chờ cá cắn ngắn hơn **20 %**, hiệu ứng cháy bị dập như khi xuống nước, tầm phát hiện của quái giảm **15 %**.
- **D4 — Giông.** Có mọi tác dụng của mưa, thêm sét. Mỗi người chơi ở ngoài trời có trung bình một tia sét gần mình mỗi **45 giây**: vòng cảnh báo hiện **1,5 giây**, rồi gây **15 %** máu tối đa trong bán kính **1,5 ô**, cho cả quái lẫn người. Sét không giết người chơi (dừng ở 1 HP), không phá công trình, không đánh vào làng. Quái chết vì sét không cho phần thưởng.
- **D5 — Ngoài trời** là ô không có mái theo hệ thống phòng sẵn có.
- **D6 — Cấu hình.** `resources/config/weather.json` nằm trong `Program.ServerOnlyDocuments`.
- **D7 — Gói tin.** Thời tiết dùng `WorldEnvironmentSync`. S2C mới `LightningWarning` (`0x1136`: vị trí, tick đánh). `WireProtocol.Version` giữ **1**. Không migration: sau khi khởi động lại, khoảng hiện tại cho cùng kết quả.

## Alternatives considered

- **Thời tiết theo vùng.** Hoãn: gói đồng bộ hiện dùng chung cho cả world, và hai người đứng gần nhau có thể thấy khác nhau.
- **Mưa làm chậm người chơi.** Bỏ: phạt mọi người 25 % thời gian mà không có cách tránh.

## Consequences

- Mái nhà và làng thành chỗ trú có ích.
- Trần vàng của câu cá ([ADR-083](ADR-083-fishing.md) D6) phải tính với thời gian chờ khi mưa.
