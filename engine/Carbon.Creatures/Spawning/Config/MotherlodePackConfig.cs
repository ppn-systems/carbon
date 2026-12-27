// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>The pack that comes out of the dark while a motherlode is broken (ADR-194 D9).</summary>
public sealed record MotherlodePackConfig
{
    /// <summary>Gets how many monsters come for one player.</summary>
    public int Size { get; init; } = 3;

    /// <summary>Gets how many more come for each further player who took part.</summary>
    public int PerExtraPlayer { get; init; } = 1;

    /// <summary>Gets the most one pack holds.</summary>
    public int Max { get; init; } = 6;

    /// <summary>Gets how long before it comes the pack is told, in seconds.</summary>
    public float WarningSeconds { get; init; } = 0.5f;

    /// <summary>Gets the size of the pack called on <paramref name="players"/> players.</summary>
    public int SizeFor(int players) => Math.Min(this.Max, this.Size + (this.PerExtraPlayer * Math.Max(0, players - 1)));
}
