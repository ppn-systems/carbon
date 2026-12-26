# ADR-119: Bỏ toàn bộ mã đọc dữ liệu cũ

- **Date**: 2026-12-24
- **Status**: Accepted
- **Amends**: [ADR-039](ADR-039-no-save-compatibility-before-release.md) D4, D5
- **Update 2026-12-26**: [ADR-167](ADR-167-one-schema-text-for-both-databases.md) amends D1 and D3: one schema text and one version number serve both databases.
- **Scope**: `server/Carbon.Infrastructure`, `server/Carbon.Application`, `engine/`, `desktop/`

## Context

ADR-039 bỏ tương thích bản lưu cũ nhưng giữ lại vài phần. Hiện lược đồ cơ sở dữ liệu dựng qua 45 bước nâng cấp, viết hai lần cho SQLite và PostgreSQL, và nhiều chỗ còn đọc dạng dữ liệu không ai ghi nữa. Chủ dự án quyết định không giữ tương thích với bản cũ.

## Decision

- **D1 — Một lược đồ.** Mỗi hệ cơ sở dữ liệu có đúng một câu lệnh dựng lược đồ hiện tại và một số phiên bản lược đồ. Không còn chuỗi bước nâng cấp.
- **D2 — Cơ sở dữ liệu khác phiên bản bị từ chối.** Máy chủ dừng lúc khởi động với một câu nói rõ file hoặc cơ sở dữ liệu nào, phiên bản nào, và cách tạo mới. Máy chủ không tự xóa hay tự sửa dữ liệu.
- **D3 — Đổi lược đồ sau này** là sửa câu lệnh và tăng số phiên bản. Khi có bản phát hành cho người chơi thật, một ADR mới phải nói cách nâng cấp.
- **D4 — Không đọc dạng cũ.** Mã chỉ để hiểu dữ liệu, cấu hình hay trường mà phiên bản hiện tại không ghi ra bị xóa cùng kiểm thử của nó.
- **D5 — Không đổi:** số opcode và giá trị enum đã nghỉ vẫn không được dùng lại (ADR-038), và phiên bản giao thức vẫn được kiểm tra khi kết nối. Đây là bảo vệ, không phải tương thích.

## Alternatives considered

- **Tự xóa cơ sở dữ liệu cũ.** Bỏ: một lần chạy nhầm bản có thể làm mất dữ liệu của người vận hành.

## Consequences

- Mọi máy chủ và thế giới chơi đơn tạo trước thay đổi này phải tạo mới.
