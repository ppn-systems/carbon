// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Resolved fast-travel destination returned by <see cref="WaystoneTravelService"/>.
/// </summary>
/// <param name="WorldId">Target world identifier.</param>
/// <param name="TileX">Target tile X coordinate.</param>
/// <param name="TileY">Target tile Y coordinate.</param>
/// <param name="Kind">Destination category.</param>
public readonly record struct WaystoneDestination(
    string WorldId,
    int TileX,
    int TileY,
    WaystoneDestinationKind Kind);
