# ADR-116: Bản đồ đã khám phá tách theo máy chủ

- **Date**: 2026-12-24
- **Status**: Accepted
- **Builds on**: [ADR-062](ADR-062-worldgen-climate-ecotones-and-spaced-landmarks.md) D5
- **Scope**: `desktop/`

## Context

Tên file bản đồ đã khám phá gồm thế giới, hạt giống, phiên bản sinh thế giới và nhân vật. Hạt giống mặc định giống nhau ở mọi máy chủ, nên ghim, dấu chỗ chết và vùng đã đi của máy chủ này hiện ở máy chủ khác.

## Decision

- **D1 — Thêm nơi chơi vào tên file.** Tên file có thêm địa chỉ máy chủ và cổng, hoặc mã của thế giới chơi đơn. Quy tắc tên của ADR-062 D5 được bổ sung, định dạng bên trong giữ nguyên.
- **D2 — Tên an toàn.** Nơi chơi được viết bằng ký tự hợp lệ cho tên file trên mọi hệ điều hành, và hai nơi khác nhau không trùng tên.
- **D3 — File cũ.** File không có nơi chơi không được đọc và không bị xóa (ADR-039).

## Alternatives considered

- **Máy chủ gửi mã thế giới riêng.** Bỏ: cần đổi gói tin.

## Consequences

- Người chơi khám phá lại bản đồ một lần sau khi cập nhật. Cùng một máy chủ vào bằng hai địa chỉ khác nhau sẽ có hai bản đồ.
