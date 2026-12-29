# ADR-114: Tính trước vị trí làng và công trình ngoài tick

- **Date**: 2026-12-24
- **Status**: Accepted
- **Builds on**: [ADR-045](ADR-045-prewarm-road-sites-off-the-tick.md), [ADR-062](ADR-062-worldgen-climate-ecotones-and-spaced-landmarks.md)
- **Scope**: `engine/Carbon.Maps`, `server/`, `desktop/`

## Context

Khi người chơi đi vào vùng đất mới, `PointOfInterestResolver` thử tới 40 điểm cho mỗi ô công trình ngay trong tick. Việc đó có thể kéo theo dựng một vùng sông, tốn hàng trăm mili giây, trong lúc cả thế giới chờ. ADR-045 chỉ dựng trước vùng sông quanh người chơi.

## Decision

- **D1 — Tính trước.** Khi người chơi sang chunk khác, các ô công trình mà các chunk sắp nạp cần tới, rộng thêm một vòng ô, được tính trên thread pool.
- **D2 — Dùng chung kết quả.** Mỗi ô chỉ tính một lần. Tick cần một ô đang tính thì chờ chính lần tính đó, không dùng kết quả tạm.
- **D3 — Thế giới không đổi.** Bật hay tắt tính trước đều cho ra chunk giống nhau từng byte.
- **D4 — Giới hạn và dừng.** Dùng chung giới hạn số việc nền và cách dừng khi tắt server của ADR-045 (D5, D6, D9, D10). Việc nền không giữ khóa của thế giới.

## Alternatives considered

- **Chỉ dựng vùng sông xa hơn.** Bỏ: việc thử 40 điểm vẫn nằm trong tick.
- **Sinh cả chunk ngoài tick.** Bỏ lúc này: đổi cách nạp và công bố chunk, cần số đo riêng. Nay đã làm theo [ADR-214](ADR-214-land-made-ahead.md).

## Consequences

- Tốn thêm CPU nền khi người chơi khám phá; tick không phải chờ nếu việc nền kịp xong trước.
- Dịch chuyển tới vùng chưa ai đến vẫn có thể phải chờ.
