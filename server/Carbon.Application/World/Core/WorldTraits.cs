// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Worlds;

namespace Carbon.Application.World.Core;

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
    public bool IsWar => this.Grows(WorldGeneratorKinds.Warfield);

    /// <summary>The challenge tower.</summary>
    public bool IsTower => this.Grows(WorldGeneratorKinds.Tower);

    /// <summary>The party rifts.</summary>
    public bool IsRift => this.Grows(WorldGeneratorKinds.Rift);

    /// <summary>A mine: caverns, under the ground of the surface.</summary>
    public bool IsCavern => GrowsCaverns(this.GeneratorKind);

    /// <summary>The underworld: the land under the mines (ADR-227).</summary>
    public bool IsDeep => this.Grows(WorldGeneratorKinds.Underworld);

    /// <summary>Under the ground of another world, a mine or what lies below it (ADR-227).</summary>
    public bool IsUnderground => WorldGeneratorKinds.IsUnderground(this.GeneratorKind);

    /// <summary>A world of closed arenas: nothing there pays, drops or is built (ADR-095, ADR-106).</summary>
    public bool IsArena => this.IsTower || this.IsRift;

    /// <summary>ADR-095: safe zones and arenas are bare; nothing is built, planted or harvested there.</summary>
    public bool IsBuildingForbidden => this.IsSafeZone || this.IsArena;

    /// <summary>Whether a terrain generator makes caverns; for a world that is not built yet.</summary>
    public static bool GrowsCaverns(string generatorKind) =>
        string.Equals(generatorKind, WorldGeneratorKinds.Cavern, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a terrain generator makes the underworld; for a world that is not built yet.</summary>
    public static bool GrowsUnderworld(string generatorKind) =>
        string.Equals(generatorKind, WorldGeneratorKinds.Underworld, StringComparison.OrdinalIgnoreCase);

    private bool Grows(string generator) => string.Equals(this.GeneratorKind, generator, StringComparison.OrdinalIgnoreCase);
}
