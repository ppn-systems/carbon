// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Tower;

/// <summary>One item stack of a milestone reward in <c>tower.json</c>.</summary>
public sealed record TowerRewardEntry
{
    /// <summary>Gets or sets the item code.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets the stack size.</summary>
    public int Count { get; set; }
}
