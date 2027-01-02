// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures;

/// <summary>Where the boss lairs are. A kind with no source has no lairs.</summary>
/// <param name="Abyss">Source of the abyss lairs; with <c>spawning.json → bossLairs</c> it registers them.</param>
/// <param name="Land">Factory of the source of each land-biome lair.</param>
/// <param name="Cavern">Source of the cavern lairs; with <c>spawning.json → cavernBossLairs</c> it registers them.</param>
/// <param name="Underworld">Source of the underworld lairs; with <c>spawning.json → underworld.bossLair</c> it registers them.</param>
public readonly record struct LairSources(
    ILairSource? Abyss = null,
    Func<BossLairConfig, ILairSource>? Land = null,
    ILairSource? Cavern = null,
    ILairSource? Underworld = null);
