# ADR-113: Luống đất trong trận phòng thủ giữ cây

- **Date**: 2026-12-24
- **Status**: Accepted
- **Amends**: [ADR-103](ADR-103-farming.md) D1 và D9 — chỉ với luống bị phá trong trận phòng thủ
- **Builds on**: [ADR-096](ADR-096-base-defence-waves.md)
- **Scope**: `server/`, `docs/world/farming.md`

## Context

Trận phòng thủ kết thúc thì công trình bị phá trong trận được dựng lại (ADR-096 D4), và lò nung giữ nguyên thứ bên trong. Luống đất dựng lại thì trống, và vì luống bị phá không tính vào giới hạn nên chủ có thể vượt 64 luống.

## Decision

- **D1 — Giữ cây.** Luống bị phá **trong trận** giữ cây, thời gian lớn và nước tới khi được dựng lại. Trong lúc bị phá thì cây không lớn, và không ai thao tác được.
- **D2 — Giới hạn.** Luống đang chờ dựng lại vẫn tính vào giới hạn 64 của chủ.
- **D3 — Không dựng lại được.** Chỗ đó đã bị chiếm thì cây mất cùng tàn tích, như công trình khác.
- **D4 — Lưu trữ.** Bản ghi luống sống tới khi tàn tích mất. Server tắt giữa trận cho kết quả như D1. Không migration.
- **D5 — Ngoài trận.** Luống bị phá hay dỡ ngoài trận thì mất cây như ADR-103 D9.

## Alternatives considered

- **Trả hạt giống.** Bỏ: người chơi vẫn mất tới 90 phút trồng vì một trận đã thắng.

## Consequences

- `farm_plots` có thể giữ bản ghi của một ô tạm thời không có công trình.
