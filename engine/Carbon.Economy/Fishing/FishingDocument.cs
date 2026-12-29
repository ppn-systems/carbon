// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Fishing;

/// <summary>
/// JSON shape of <c>resources/config/fishing.json</c> (server-only, ADR-083 D3). Never served over config sync.
/// </summary>
public sealed record FishingDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets how far from the fisher a water tile may be cast at, in tiles.</summary>
    public float CastRangeTiles { get; set; }

    /// <summary>Gets or sets how long after the bite a reel still lands the fish, in seconds.</summary>
    public float ReelWindowSeconds { get; set; }

    /// <summary>Gets or sets the rods, worst first: a fish's <c>minRod</c> also allows every later rod.</summary>
    public IReadOnlyList<FishingRodEntry> Rods { get; set; } = [];

    /// <summary>Gets or sets the fish table.</summary>
    public IReadOnlyList<FishingFishEntry> Fish { get; set; } = [];

    /// <summary>Gets or sets the rules of the contest after a strike.</summary>
    public FishingFightEntry Fight { get; set; } = new();

    /// <summary>Gets or sets the classes of weight.</summary>
    public FishingSizeEntry Size { get; set; } = new();

    /// <summary>Gets or sets what comes up instead of a fish.</summary>
    public FishingRubbishEntry Rubbish { get; set; } = new();

    /// <summary>Gets or sets the baits.</summary>
    public IReadOnlyList<FishingBaitEntry> Bait { get; set; } = [];
}
