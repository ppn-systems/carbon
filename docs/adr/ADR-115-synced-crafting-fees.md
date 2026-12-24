# ADR-115: Cho client biết phí chế tác

- **Date**: 2026-12-24
- **Status**: Accepted
- **Builds on**: [ADR-014](ADR-014-server-authoritative-config.md)
- **Scope**: `resources/config`, `engine/Carbon.Economy`, `server/`, `desktop/`

## Context

Máy chủ thu phí vàng khi chế tác, có món hơn 14.000 vàng, nhưng cửa sổ chế tác không hiện phí. Bảng phí nằm trong `economy.json`, tài liệu mà ADR-014 D10 cấm gửi cho client.

## Decision

- **D1 — Tách bảng phí.** Khối `craftingFees` chuyển từ `economy.json` sang `resources/config/crafting_fees.json`, giữ nguyên mọi con số.
- **D2 — Đồng bộ.** Tài liệu mới được gửi cho client như các tài liệu cấu hình khác. `economy.json` vẫn chỉ ở máy chủ.
- **D3 — Một công thức.** Client và máy chủ dùng chung một hàm tính phí. Máy chủ vẫn quyết định và thu phí; client chỉ hiển thị.

## Alternatives considered

- **Gửi cả `economy.json`.** Bỏ: lộ tỉ lệ rơi đồ và các số chỉ dành cho máy chủ.
- **Gói tin báo phí từng công thức.** Bỏ: thêm gói tin cho dữ liệu không đổi.

## Consequences

- Phí chế tác không còn là thông tin kín. Máy chủ đã sửa phí phải chuyển số của mình sang tài liệu mới.
