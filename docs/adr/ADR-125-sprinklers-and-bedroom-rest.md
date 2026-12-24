# ADR-125: Vòi tưới và phòng ngủ

- **Date**: 2026-12-24
- **Status**: Accepted
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amends**: [ADR-103](ADR-103-farming.md) (D4, D8), [ADR-046](ADR-046-construction-upgrades.md) (D4)

## Context

Nông trại phải tưới tay 30 phút một lần, và phòng ngủ chỉ cộng một hệ số stamina viết cứng trong code. Chủ dự án giao phiên điều phối quyết chi tiết (prompt 134).

## Decision

- **D1 — Công trình.** `StructureKind.Sprinkler = 59` (2 thỏi sắt, 4 đá, 1 dây thừng) tưới 8 ô quanh nó; `SteelSprinkler = 60` (2 thỏi thép, 1 pha lê mana) tưới vùng 5x5. Dựng bằng búa thợ, chỉ trên đất trồng được ở Overworld. Mỗi nhân vật tối đa **8** vòi (cả hai loại, tính cả bản vẽ). Bán kính và giới hạn nằm trong `farming.json`.
- **D2 — Luống được phục vụ.** Luống của chủ vòi, và của người chơi mà chủ vòi đã cho quyền xây (`/trust`). Chỉ vòi đã xây xong mới tưới; bản vẽ và đống đổ nát không tưới.
- **D3 — Tính theo thời gian, không tick.** Luống nằm trong vùng phủ được coi là ướt từ lúc vòi đứng lên. Vùng phủ không được lưu: server suy ra từ các công trình và bảng quyền. Trước mỗi lần vùng phủ của một luống đổi (xây, phá, bị đánh sập, `/trust`, `/untrust`), server chốt phần đã lớn. Lúc khởi động, vùng phủ được đặt lại mà không chốt, vì không có gì đổi khi server tắt. Ngoại lệ: trận phòng thủ bị khởi động lại cắt ngang thì vòi vỡ được dựng lại lúc khởi động. Luống không còn vòi nào khác đứng phục vụ chỉ được tính phần lớn nhờ nước và mưa trong thời gian đó.
- **D4 — Gói tin.** `FarmPlotSync.PlotFlags` thêm bit `FlagSprinkled = 4`. Client coi luống có bit này là luôn ướt. `WireProtocol.Version` giữ **1**. Tưới tay một luống đã có vòi bị từ chối và không tốn nước.
- **D5 — Phòng ngủ.** Bỏ hệ số stamina `x1.25` khi ngủ trong phòng ngủ. Thay bằng `needs.json` `bedroomRestBonus = 0.5`, cộng vào thưởng nghỉ của phòng (`RoomRestBonus`) khi đang ngủ trên giường trong phòng ngủ.

## Alternatives considered

- **Lưu mốc vòi vào bảng `farm_plots`.** Bỏ: phải đổi schema cho một giá trị suy ra được từ công trình.
- **Gửi `WateredSeconds` cực lớn thay cho bit mới.** Bỏ: HUD sẽ phải đoán một con số ma thuật.
- **Tưới theo tick.** Bỏ: ADR-103 D5.

## Consequences

- Sản lượng tối đa của 64 luống không đổi (test kinh tế đã giả định trồng liên tục), nên giới hạn 40 % của ADR-103 D7 vẫn giữ.
- Ngủ trong phòng ngủ hồi độ nghỉ nhanh hơn thay vì hồi stamina nhanh hơn.
