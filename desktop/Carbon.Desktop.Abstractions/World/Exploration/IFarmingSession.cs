// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Abstractions.World.Exploration;

/// <summary>Farm plots and the work on them (ADR-065).</summary>
public interface IFarmingSession
{
    /// <summary>Gets the plots the server has described.</summary>
    FarmPlotStore? Plots { get; }

    /// <summary>Asks to plant the held seed on a plot; <see langword="false"/> when nothing was sent.</summary>
    bool TryPlant(int tileX, int tileY);

    /// <summary>Asks to water a plot; <see langword="false"/> when nothing was sent.</summary>
    bool TryWater(int tileX, int tileY);

    /// <summary>Asks to harvest a plot; <see langword="false"/> when nothing was sent.</summary>
    bool TryHarvest(int tileX, int tileY);

    /// <summary>Asks to pull up what grows on a plot; <see langword="false"/> when nothing was sent.</summary>
    bool TryClearPlot(int tileX, int tileY);
}
