// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text.Json.Serialization;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>The pack that comes out of the dark while a motherlode is broken (ADR-194 D9).</summary>
public sealed record MotherlodePackConfig
{
    /// <summary>Gets how many monsters come for one player.</summary>
    [JsonInclude]
    public int Size { get; internal set; } = 3;

    /// <summary>Gets how many more come for each further player who took part.</summary>
    [JsonInclude]
    public int PerExtraPlayer { get; internal set; } = 1;

    /// <summary>Gets the most one pack holds.</summary>
    [JsonInclude]
    public int Max { get; internal set; } = 6;

    /// <summary>Gets how long before it comes the pack is told, in seconds.</summary>
    [JsonInclude]
    public float WarningSeconds { get; internal set; } = 0.5f;

    /// <summary>Gets the size of the pack called on <paramref name="players"/> players.</summary>
    public int SizeFor(int players) => Math.Min(this.Max, this.Size + (this.PerExtraPlayer * Math.Max(0, players - 1)));
}
