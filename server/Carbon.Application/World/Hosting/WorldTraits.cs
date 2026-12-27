// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Generators;

namespace Carbon.Application.World.Hosting;

/// <summary>What a world is from its first tick to its last: its ruleset and terrain, and what follows from them.</summary>
/// <param name="kind">The ruleset classification (ADR-050).</param>
/// <param name="generatorKind">The terrain generator key (ADR-050).</param>
internal sealed class WorldTraits(WorldKind kind, string generatorKind)
{
    public WorldKind Kind { get; } = kind;

    public string GeneratorKind { get; } = generatorKind;

    /// <summary>A town hub.</summary>
    public bool IsTown => this.Kind == WorldKind.TownHub;

    /// <summary>ADR-050 D1: a town is a safe zone — no combat, no building, no harvesting.</summary>
    public bool IsSafeZone => this.IsTown;

    /// <summary>The guild war battlefield.</summary>
    public bool IsWar => this.Grows(WorldGeneratorFactory.WarfieldKind);

    /// <summary>The challenge tower.</summary>
    public bool IsTower => this.Grows(WorldGeneratorFactory.TowerKind);

    /// <summary>The party rifts.</summary>
    public bool IsRift => this.Grows(WorldGeneratorFactory.RiftKind);

    /// <summary>Caverns, under the ground of another world.</summary>
    public bool IsCavern => GrowsCaverns(this.GeneratorKind);

    /// <summary>A world of closed arenas: nothing there pays, drops or is built (ADR-095, ADR-106).</summary>
    public bool IsArena => this.IsTower || this.IsRift;

    /// <summary>ADR-095: safe zones and arenas are bare; nothing is built, planted or harvested there.</summary>
    public bool IsBuildingForbidden => this.IsSafeZone || this.IsArena;

    /// <summary>Whether a terrain generator makes caverns; for a world that is not built yet.</summary>
    public static bool GrowsCaverns(string generatorKind) =>
        string.Equals(generatorKind, WorldGeneratorFactory.CavernKind, StringComparison.OrdinalIgnoreCase);

    private bool Grows(string generator) => string.Equals(this.GeneratorKind, generator, StringComparison.OrdinalIgnoreCase);
}
