# ADR-104: Thú cưng

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-036](ADR-036-status-effect-levels-and-monster-effect-abilities.md), [ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md), [ADR-084](ADR-084-consensual-duels.md)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Người chơi một mình không có bạn đồng hành, và quái nhỏ chỉ để săn. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Thuần phục.** Sáu loài mặt đất bình thường trong `pets.json`, trải từ vùng dễ tới vùng khó. Quái thường (không phải tinh anh hay trùm) còn dưới **25 %** máu, dùng **mồi thuần thú** (mã 426, chế tạo) trong 3 ô. Cơ hội 35 %, mỗi lần hụt cộng 15 % cho lần sau với cùng loài. Thành công thì con quái biến mất, không cho đồ hay SM.
- **D2 — Chuồng.** Tối đa **6** thú mỗi nhân vật, mỗi lúc một con đi theo. Không bán, không trao đổi; thả thì mất.
- **D3 — Chiến đấu.** Thú đi theo và đánh mục tiêu chủ đang đánh hoặc con đang đánh chủ. Sát thương thú không quá **10 %** sát thương của chủ cùng cấp. Đòn của thú tính là của chủ khi chia SM, đồ và truy nã. Thú không đánh và không trúng đòn của người chơi.
- **D4 — Lớn lên.** Cấp 1–**30**, từ kinh nghiệm riêng, không trừ vào phần của chủ. Hình to dần ở cấp 10 và 20. Mỗi loài một nét riêng nhỏ, không cộng chỉ số cho chủ: nhặt đồ của chủ trong 4 ô, báo quái gần, phát sáng, làm chậm, hút sự chú ý, hoặc tìm khoáng.
- **D5 — No và gục.** Ăn thịt, cá hay nông sản; hết no thì vẫn đi theo nhưng không đánh. Hết máu thì gục, **3 phút** sau trở lại. Thú không chết vĩnh viễn.
- **D6 — Nơi không có thú.** Đấu tay đôi, bang chiến, tháp, và khi chủ đang bơi hoặc ở trên thuyền: thú được cất rồi trở lại.
- **D7 — Gói tin.** `EntityKind.Pet = 5` trong `EntitySpawn`. C2S `PetCommand` (`0x120C`: gọi, cất, cho ăn, thả). S2C `PetStatus` (`0x123E`: chuồng và con đang gọi). Phím mặc định `K`. `WireProtocol.Version` giữ **1**.
- **D8 — Lưu trữ (migration `0041_character_pets`).** Loài, cấp, kinh nghiệm, độ no, con đang gọi.

## Alternatives considered

- **Thú là vật phẩm.** Bỏ: mất đồ là mất thú, và phải mã hóa trạng thái vào ô túi.
- **Phối giống.** Hoãn: cần đủ loài trước.

## Consequences

- Mỗi người có thêm một thực thể: phải đo lại tick với 200 người có thú.
- Đấu trường và hầm ngục sau này phải nói rõ có cho thú vào không.
