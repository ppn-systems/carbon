# ADR-117: Gói thời tiết cho client biết lịch có mưa hay không

- **Date**: 2026-12-24
- **Status**: Accepted
- **Builds on**: [ADR-091](ADR-091-weather-with-gameplay-effect.md), [ADR-103](ADR-103-farming.md)
- **Scope**: `contracts/Carbon.Contracts.Maps`, `server/`, `desktop/Carbon.Desktop.Networking`

## Context

Luống cây lớn theo lịch thời tiết và mốc thời gian đã lưu (ADR-103 D5). Lệnh `/weather` thắng lịch tới hết khoảng hiện tại (ADR-091 D2) nhưng không đổi luống. `WorldEnvironmentSync` chỉ mang thời tiết đang hiện, nên client coi mưa do lệnh là mưa tưới luống: cây trông đã chín mà máy chủ không cho thu hoạch.

## Decision

- **D1 — Một cờ.** `WorldEnvironmentSync` thêm một trường ở cuối: lịch của khoảng hiện tại có mưa hoặc giông hay không.
- **D2 — Cách dùng.** Client đếm luống theo cờ này. Bầu trời, âm thanh và mọi thứ khác vẫn theo `Weather`.
- **D3 — Phiên bản.** `WireProtocol.Version` giữ **1** ([ADR-073](ADR-073-pre-release-protocol-version-baseline.md)).

## Alternatives considered

- **Cho `/weather` tưới luống.** Bỏ: lệnh không được lưu, nên cùng một luống sẽ cho kết quả khác sau khi máy chủ khởi động lại.
- **Client tự tính lịch.** Bỏ: lịch sinh từ khóa bí mật của máy chủ ([ADR-026](ADR-026-server-secret-gameplay-entropy.md)).

## Consequences

- Dưới một thời tiết do lệnh, client thấy trời mưa mà luống vẫn khô, đúng như máy chủ tính.
- Client và máy chủ phải cùng bản, như mọi lần đổi gói tin trước khi phát hành.
