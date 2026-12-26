// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Maps.Travel;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Data-driven definition of a playable world zone loaded from <c>worlds.json</c> (ADR-050).
/// </summary>
public sealed record WorldTemplate(
    string WorldId,
    WorldKind WorldKind,
    string GeneratorKind,
    ulong WorldSeed,
    float TileSize,
    float Frequency,
    bool IsStarterDefault,
    int SpawnX,
    int SpawnY,
    IReadOnlyList<WorldPortalLink> Portals)
{
    /// <summary>Gets the times of the journeys by hand, the same for every world of a catalog (ADR-187).</summary>
    public JourneyTimings Journeys { get; init; } = JourneyTimings.Shipped;
}
