// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Definitions;

namespace Carbon.Items.LuckyWheel;

/// <summary>
/// JSON shape of one public wedge entry inside <c>resources/config/lucky_wheel.json</c> (ADR-082).
/// Server roll weights live exclusively in server-only <c>lucky_wheel_odds.json</c> so clients never receive drop rates.
/// </summary>
public sealed record LuckyWheelWedgeDefinition
{
    /// <summary>Gets or sets the zero-based contiguous wedge index (<c>0..N-1</c>).</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the stable symbolic wedge code (<c>lower_snake</c>).</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the reward kind (<c>item</c>, <c>gold</c>, or <c>diamond</c>).</summary>
    public LuckyWheelRewardKind RewardKind { get; set; }

    /// <summary>Gets or sets the <c>items.json</c> code when <see cref="RewardKind"/> is <see cref="LuckyWheelRewardKind.Item"/>.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets the item stack quantity or currency amount granted on win.</summary>
    public int Amount { get; set; }

    /// <summary>Gets or sets the visual rarity band displayed on the wheel wedge.</summary>
    public ItemRarity Rarity { get; set; }

    /// <summary>Gets or sets a value indicating whether landing on this wedge triggers jackpot celebration effects.</summary>
    public bool IsJackpot { get; set; }
}
