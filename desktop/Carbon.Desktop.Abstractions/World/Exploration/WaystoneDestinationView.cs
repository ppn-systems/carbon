// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Abstractions.World.Exploration;

/// <summary>One destination of a waystone as the window shows it (ADR-126).</summary>
/// <param name="Id">Id the client travels by.</param>
/// <param name="Name">Player-given name, or empty.</param>
/// <param name="Kind">What it is.</param>
/// <param name="WorldId">World it is in.</param>
/// <param name="TileX">Tile X.</param>
/// <param name="TileY">Tile Y.</param>
/// <param name="Biome">Biome of the tile.</param>
public readonly record struct WaystoneDestinationView(
    ulong Id,
    string Name,
    WaystoneDestinationKind Kind,
    string WorldId,
    int TileX,
    int TileY,
    BiomeKind Biome);
