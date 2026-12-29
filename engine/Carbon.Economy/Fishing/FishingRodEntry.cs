// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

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

    /// <summary>Gets or sets the shares of small, common, large and giant fish this rod hooks (ADR-209).</summary>
    public IReadOnlyList<int> Sizes { get; set; } = [];

    /// <summary>Gets or sets what the chance of rubbish is multiplied by on this rod.</summary>
    public float Rubbish { get; set; } = 1f;
}
