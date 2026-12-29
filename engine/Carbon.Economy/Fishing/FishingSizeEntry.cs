// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Fishing;

/// <summary>The <c>size</c> block of <c>fishing.json</c> (ADR-209): where the classes of weight begin, and what weight adds to a contest.</summary>
public sealed record FishingSizeEntry
{
    /// <summary>Gets or sets where common begins, as a share of the way from a species' least weight to its greatest.</summary>
    public float Common { get; set; } = 0.5f;

    /// <summary>Gets or sets where large begins.</summary>
    public float Large { get; set; } = 0.65f;

    /// <summary>Gets or sets where giant begins.</summary>
    public float Giant { get; set; } = 0.88f;

    /// <summary>Gets or sets the difficulty the greatest weight adds; lighter fish add in proportion.</summary>
    public int DifficultyAtGreatest { get; set; } = 12;

    /// <summary>Gets or sets the difficulty a giant adds on top.</summary>
    public int GiantDifficulty { get; set; } = 10;
}
