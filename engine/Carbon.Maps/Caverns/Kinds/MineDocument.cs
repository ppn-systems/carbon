// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>The data of <c>mines.json</c>: what the five kinds of mine hold (ADR-194).</summary>
internal sealed class MineDocument
{
    public int Version { get; init; }

    public float TrapDamageFirstLand { get; init; }

    public float TrapDamageLastLand { get; init; }

    public float TrapDensityLastLand { get; init; }

    public float FavourFactor { get; init; }

    public int MotherlodeChancePercent { get; init; }

    public int ChamberCacheChancePercent { get; init; }

    public List<MineBandDocument>? Bands { get; init; }

    public List<MineTrapDocument>? Traps { get; init; }

    public List<MineRowDocument>? Kinds { get; init; }
}
