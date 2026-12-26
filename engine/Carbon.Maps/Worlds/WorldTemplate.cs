// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Maps.Generators;
using Carbon.Maps.Travel;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Data-driven definition of a playable world zone loaded from <c>worlds.json</c> (ADR-050).
/// </summary>
/// <param name="WorldId">The world's id.</param>
/// <param name="WorldKind">The ruleset classification.</param>
/// <param name="GeneratorKind">The terrain generator key.</param>
/// <param name="OwnSeed">
/// The seed <c>worlds.json</c> gives the world (<c>worldSeed</c>), or <see langword="null"/> for a world that takes the
/// server's (ADR-175 D2).
/// </param>
/// <param name="TileSize">Tile size in world units.</param>
/// <param name="Frequency">Macro terrain noise frequency.</param>
/// <param name="IsStarterDefault">Whether new players enter this world.</param>
/// <param name="Portals">The portals out of this world.</param>
public sealed record WorldTemplate(
    string WorldId,
    WorldKind WorldKind,
    string GeneratorKind,
    ulong? OwnSeed,
    float TileSize,
    float Frequency,
    bool IsStarterDefault,
    IReadOnlyList<WorldPortalLink> Portals)
{
    /// <summary>Gets the times of the journeys by hand, the same for every world of a catalog (ADR-187).</summary>
    public JourneyTimings Journeys { get; init; } = JourneyTimings.Shipped;

    /// <summary>
    /// Gets whether the world's changes are stored, and with them what it grows from (ADR-175 D1). The arenas and the war
    /// field are built anew at every start.
    /// </summary>
    public bool KeepsChanges =>
        !this.Grows(WorldGeneratorFactory.TowerKind)
        && !this.Grows(WorldGeneratorFactory.RiftKind)
        && !this.Grows(WorldGeneratorFactory.WarfieldKind);

    /// <summary>Gets whether the world is the procedural surface, the generator of every kind that names no other.</summary>
    internal bool IsSurface => this.KeepsChanges && !this.IsCavern && !this.Grows(WorldGeneratorFactory.SkyhavenKind);

    /// <summary>Gets whether the world lies under the surface.</summary>
    internal bool IsCavern => this.Grows(WorldGeneratorFactory.CavernKind);

    /// <summary>The seed the world is built with on a server of <paramref name="serverSeed"/> (ADR-175 D2).</summary>
    public ulong SeedOn(ulong serverSeed) => this.OwnSeed ?? serverSeed;

    private bool Grows(string generator) => string.Equals(this.GeneratorKind, generator, StringComparison.OrdinalIgnoreCase);
}
