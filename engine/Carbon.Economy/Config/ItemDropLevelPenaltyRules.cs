// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Economy.Config;

/// <summary>
/// Level-difference penalty rules for item drops (<c>economy.json → itemDropLevelPenalty</c>): prevents over-leveled
/// characters from farming low-level zones at full drop speed while keeping a floor for crafting materials.
/// </summary>
public sealed record ItemDropLevelPenaltyRules
{
    /// <summary>Gets or sets how many levels above the source a player can be without item drop reduction.</summary>
    public int GraceGap { get; set; } = 8;

    /// <summary>Gets or sets the drop rate reduction (percent) per level above <see cref="GraceGap"/>.</summary>
    public int PenaltyPercentPerLevel { get; set; } = 10;

    /// <summary>Gets or sets the minimum item drop percentage (floor) when heavily over-leveled.</summary>
    public int MinPercent { get; set; } = 15;

    /// <summary>Gets or sets a value indicating whether bosses are exempt from the item drop penalty.</summary>
    [JsonPropertyName("bossExempt")]
    public bool IsBossExempt { get; set; } = true;
}
