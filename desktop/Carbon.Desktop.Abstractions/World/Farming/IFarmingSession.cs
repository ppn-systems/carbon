// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Farming;

namespace Carbon.Desktop.Abstractions.World.Farming;

/// <summary>Farm plots and the work on them (ADR-065).</summary>
public interface IFarmingSession
{
    /// <summary>Gets the plots the server has described.</summary>
    FarmPlotStore? Plots { get; }

    /// <summary>Asks for one step of farm work on a tile.</summary>
    /// <param name="action">The work.</param>
    /// <param name="tileX">Tile column.</param>
    /// <param name="tileY">Tile row.</param>
    /// <returns><see langword="false"/> when the request could not be sent.</returns>
    bool TryFarm(FarmActionKind action, int tileX, int tileY);
}
