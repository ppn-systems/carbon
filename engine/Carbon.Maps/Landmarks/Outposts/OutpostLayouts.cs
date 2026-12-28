// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>
/// Draws the layout of a site (ADR-205 D1): each kind has three shapes, and the site's own tile rolls what differs
/// within a shape, so no two places are alike. It allocates; ask when a place is built or raised, not on a tick.
/// </summary>
public static class OutpostLayouts
{
    /// <summary>The tiles from the banner to the edge of every layout.</summary>
    public const int Reach = 7;

    /// <summary>The farthest any layout reaches from its banner.</summary>
    public const int MaxReach = 8;

    /// <summary>The shapes a kind has.</summary>
    public const int Shapes = 3;

    private const ulong LayoutSalt = 0x4C41594F55545321UL;

    /// <summary>Gets the layout of a site.</summary>
    public static OutpostLayout Of(in OutpostSite site)
    {
        DeterministicRandom random = new(SpatialHash.MixCell(LayoutSalt ^ (ulong)site.Kind, site.TileX, site.TileY));
        OutpostGrid grid = new();
        int shape = site.Variant % Shapes;
        switch (site.Kind)
        {
            case OutpostKind.BrokenWatchtower:
                WatchtowerPlan.Draw(grid, shape, ref random);
                break;
            case OutpostKind.AshenAltar:
                AshenAltarPlan.Draw(grid, shape, ref random);
                break;
            case OutpostKind.GnollCamp:
            default:
                GnollCampPlan.Draw(grid, shape, ref random);
                break;
        }

        grid.Finish(ref random);
        return new OutpostLayout(grid.Rows());
    }
}
