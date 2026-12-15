// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Definitions;

namespace Carbon.Items.LuckyWheel;

/// <summary>
/// Validated, immutable public prize wedge compiled from <c>lucky_wheel.json</c> (ADR-082).
/// Contains no roll weight or drop-rate probability; server odds live in <c>Carbon.Economy.LuckyWheel</c>.
/// </summary>
/// <param name="Index">Zero-based clockwise wedge index (<c>0..N-1</c>).</param>
/// <param name="Code">Stable <c>lower_snake</c> wedge identifier.</param>
/// <param name="RewardKind">Whether the wedge awards an item, Gold, or Diamonds.</param>
/// <param name="ItemId">Resolved <c>items.json</c> numeric item id (<c>0</c> for currency wedges).</param>
/// <param name="ItemCode">Resolved <c>items.json</c> symbolic item code (<c>""</c> for currency wedges).</param>
/// <param name="Amount">Units of the item or currency awarded.</param>
/// <param name="Rarity">Visual rarity band for wedge tinting and showcase cards.</param>
/// <param name="IsJackpot">Whether winning this wedge triggers jackpot celebration cues.</param>
public sealed record LuckyWheelWedge(
    byte Index,
    string Code,
    LuckyWheelRewardKind RewardKind,
    uint ItemId,
    string ItemCode,
    int Amount,
    ItemRarity Rarity,
    bool IsJackpot);
