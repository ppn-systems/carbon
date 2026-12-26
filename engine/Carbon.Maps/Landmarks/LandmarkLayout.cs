// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// The planned buildings and paved streets of one point of interest. Built deterministically from the point of interest
/// and the pure terrain sampler, so the server and every client agree on it.
/// </summary>
public sealed class LandmarkLayout
{
    private readonly VillagePlot[] _plots;
    private readonly LandmarkPath[] _paths;
    private readonly (int X, int Y)[] _paved;
    private readonly (int X, int Y)[] _signs;

    internal LandmarkLayout(VillagePlot[] plots, LandmarkPath[] paths, (int X, int Y)[] paved, (int X, int Y)[] signs)
    {
        _plots = plots;
        _paths = paths;
        _paved = paved;
        _signs = signs;
    }

    /// <summary>Gets the empty layout.</summary>
    public static LandmarkLayout Empty { get; } = new([], [], [], []);

    /// <summary>
    /// Gets the settlement plots. The server materializes them as real building-grid structures owned by the village
    /// faction (ADR-025).
    /// </summary>
    public ReadOnlySpan<VillagePlot> Plots => _plots;

    /// <summary>Gets the centre lines of the village streets, lanes and the spurs to front doors (ADR-027).</summary>
    internal ReadOnlySpan<LandmarkPath> Paths => _paths;

    /// <summary>
    /// Gets the world tiles of the square, the streets, terrace, and door paths that the server paves with a
    /// player-buildable floor structure (ADR-027 revision 3), in a deterministic order.
    /// </summary>
    public ReadOnlySpan<(int X, int Y)> PavedTiles => _paved;

    /// <summary>Gets the world tiles of the signs at the village's entrances (ADR-152 D4).</summary>
    public ReadOnlySpan<(int X, int Y)> Signs => _signs;

    /// <summary>Builds the layout of a point of interest.</summary>
    /// <param name="poi">The point of interest.</param>
    /// <param name="tileAt">Pure terrain sampler.</param>
    /// <param name="structures">Building catalog whose footprints size furniture.</param>
    /// <returns>The layout.</returns>
    public static LandmarkLayout Build(in PointOfInterest poi, ITileSource tileAt, StructureCatalog structures)
    {
        ArgumentNullException.ThrowIfNull(tileAt);
        ArgumentNullException.ThrowIfNull(structures);
        if (poi.Type == PointOfInterestKind.None)
        {
            return Empty;
        }

        LandmarkPlanContext context = new(poi, tileAt, structures);
        LandmarkPlanners.Get(poi.Type)?.Plan(context);
        return context.ToLayout();
    }
}
