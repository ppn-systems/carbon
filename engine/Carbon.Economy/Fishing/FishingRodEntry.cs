// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Fishing;

/// <summary>One rod inside <c>fishing.json</c>.</summary>
public sealed record FishingRodEntry
{
    /// <summary>Gets or sets the rod's item code.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets the shortest wait for a bite, in seconds.</summary>
    public float MinWaitSeconds { get; set; }

    /// <summary>Gets or sets the longest wait for a bite, in seconds.</summary>
    public float MaxWaitSeconds { get; set; }

    /// <summary>Gets or sets the share of the track the zone of a contest covers.</summary>
    public float Zone { get; set; }
}
