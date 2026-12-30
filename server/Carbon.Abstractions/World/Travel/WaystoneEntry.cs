// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel;

namespace Carbon.Abstractions.World.Travel;

/// <summary>One destination a waystone lists (ADR-126 D6).</summary>
/// <param name="Id">Id the client travels by.</param>
/// <param name="Name">Player-given name, or empty.</param>
/// <param name="Kind">What it is.</param>
/// <param name="WorldId">World it is in.</param>
/// <param name="TileX">Tile X.</param>
/// <param name="TileY">Tile Y.</param>
/// <param name="Biome">Biome number of the tile.</param>
public readonly record struct WaystoneEntry(
    ulong Id,
    string Name,
    WaystoneDestinationKind Kind,
    string WorldId,
    int TileX,
    int TileY,
    byte Biome);
