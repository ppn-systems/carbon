# ADR-099: Cắt và ghép ngọc dùng chung gói tin khảm

- **Date**: 2026-12-23
- **Status**: Accepted
- **Amends**: [ADR-093](ADR-093-gem-sockets.md) D6 và D7
- **Scope**: `contracts/Carbon.Contracts.Items/`, `contracts/Carbon.Contracts.Social/`, `engine/Carbon.Maps/`, `server/`

## Context

ADR-093 D3 cho cắt và ghép ngọc ở lò rèn, nhưng D7 chỉ có gói tin cho khảm và tháo. Hệ công thức hiện có luôn cho một kết quả cố định, nên không cắt ra viên ngẫu nhiên được. D6 cũng chưa nói rương lưu trong `ChunkDelta` và các bảng SQL giữ ngọc thế nào.

## Decision

- **D1.** `SocketItemRequest` (`0x40A4`) có thêm byte hành động: 0 khảm, 1 tháo, 2 cắt một `rough_gem`, 3 ghép ba viên cùng loại cùng cấp. Cắt và ghép không mất vàng (phần ghép nay do [ADR-226](ADR-226-gems-to-level-five.md) sửa: ghép tốn vàng theo cấp). Viên cắt ra do server gieo bằng khóa bí mật ([ADR-026](ADR-026-server-secret-gameplay-entropy.md)).
- **D2.** `ChunkDeltaCodec` lên phiên bản **2** để rương giữ ngọc, và vẫn đọc được phiên bản 1.
- **D3.** Bảng nào lưu món đồ theo cột thì thêm cột ngọc, mặc định 0, trong migration `0039_gem_sockets`.

## Alternatives considered

- **Mười công thức ghép và năm công thức cắt.** Bỏ: cắt sẽ thành chọn loại ngọc, trái với D3 của ADR-093.

## Consequences

- Bản server cũ không đọc được chunk đã lưu bằng bản mới, giống túi đồ trong ADR-093.
