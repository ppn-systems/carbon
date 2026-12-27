// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Treasure;

/// <summary>The motherlode of <c>treasure.json</c> (ADR-194 D8, D10). Server only, as the whole file is.</summary>
public sealed class MotherlodeEntry
{
    /// <summary>Gets or sets how many common veins' worth one player gets of each stage they took part in.</summary>
    public int ShareVeins { get; set; } = 3;

    /// <summary>Gets or sets the real hours after its last stage before a motherlode is back.</summary>
    public float RegrowHours { get; set; } = 20f;
}
