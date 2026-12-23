# ADR-108: Thành tựu và danh hiệu

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-066](ADR-066-social-hub-guild-directory-and-presence-metadata.md), [ADR-079](ADR-079-codex-bestiary-and-cosmetic-wardrobe.md)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Mốc lớn của người chơi không được ghi nhận và không ai thấy. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Bốn mươi thành tựu** trong sáu nhóm: chiến đấu, khám phá, chế tạo, đời sống, xã hội, thử thách. Mỗi cái là một bộ đếm và một mốc trong `achievements.json`, đồng bộ cho client.
- **D2 — Tiến độ.** Dùng lại số đếm của sách quái, tháp, bang chiến khi có; chỉ thêm bộ đếm mới cho việc chưa ai đếm. Dữ liệu đã có từ trước được tính ngay.
- **D3 — Phần thưởng là danh hiệu,** khoảng **15** cái cho các mốc khó. Không vàng, không chỉ số.
- **D4 — Hiện danh hiệu.** Chọn một, hiện cạnh tên cho mọi người và trong thẻ người chơi. Chọn danh hiệu thì nó thay dòng cảnh giới; bỏ chọn thì cảnh giới trở lại.
- **D5 — Trên màn hình.** Tab mới trong sách (`J`), kèm thông báo khi đạt; thông báo xếp hàng, không che trận đánh. Mốc hiếm nhất báo trong chat bang.
- **D6 — Gói tin.** C2S `AchievementCommand` (`0x500B`: chọn danh hiệu). S2C `AchievementStatus` (`0x5022`) và `PlayerTitleSync` (`0x5023`, đi cùng đường với `GuildTagSync`). `WireProtocol.Version` giữ **1**.
- **D7 — Lưu trữ (migration `0044_character_achievements`).** Bộ đếm mới, mốc đã đạt, danh hiệu đang chọn.

## Alternatives considered

- **Thưởng kim cương.** Bỏ: thành tựu dễ sẽ thành nguồn kim cương cho tài khoản phụ.

## Consequences

- Tính năng mới sau này nên thêm thành tựu bằng dữ liệu.
