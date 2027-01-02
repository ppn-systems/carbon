// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Landmarks.Places;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Underworld;

/// <summary>The ruins of one kind in the underworld: each stands in a yard, which is laid level and bare.</summary>
public abstract class UnderworldYardSites : PlaceSites
{
    private const ulong MirrorSalt = 0x4D4952524F524544UL; // "MIRRORED"

    private readonly ulong _mirrorSeed;

    private protected UnderworldYardSites(ulong seed, PlaceKind kind, int cellTiles, int cellMargin, int reach, ulong salt)
        : base(seed, kind, cellTiles, cellMargin, reach, salt) => _mirrorSeed = seed ^ salt ^ MirrorSalt;

    /// <summary>Gets how far the floor is laid round a layout, in tiles.</summary>
    private protected abstract int Yard { get; }

    /// <inheritdoc/>
    public override bool Covers(in PlaceSite site, int tileX, int tileY)
    {
        if (!site.Exists)
        {
            return false;
        }

        (int halfX, int halfY) = this.HalfExtent(in site);
        return Math.Abs(tileX - site.TileX) <= halfX && Math.Abs(tileY - site.TileY) <= halfY;
    }

    /// <summary>Gets whether the tile lies within the walls of a site's ruin.</summary>
    public bool HasFloor(in PlaceSite site, int tileX, int tileY) =>
        site.Exists && RuinLayouts.Of(this.Kind, site.Variant).HasFloor(
            tileX - site.TileX, tileY - site.TileY, this.IsMirrored(site.TileX, site.TileY));

    /// <summary>Gets the plan of a site's ruin.</summary>
    public virtual RuinPlan PlanOf(in PlaceSite site)
    {
        RuinLayout layout = RuinLayouts.Of(this.Kind, site.Variant);
        bool mirrored = this.IsMirrored(site.TileX, site.TileY);
        int east = mirrored ? -1 : 1;
        RuinSide fallen = !mirrored ? layout.Fallen
            : layout.Fallen == RuinSide.East ? RuinSide.West
            : layout.Fallen == RuinSide.West ? RuinSide.East : layout.Fallen;
        return new RuinPlan(
            site.TileX - layout.HalfWidth,
            site.TileY - layout.HalfHeight,
            (2 * layout.HalfWidth) + 1,
            (2 * layout.HalfHeight) + 1,
            site.TileX + (east * layout.Focus.X),
            site.TileY + layout.Focus.Y,
            site.TileX + (east * layout.Opening.X),
            site.TileY + layout.Opening.Y,
            fallen,
            mirrored);
    }

    /// <summary>Gets whether the ruin on a tile is laid east for west, one bit of the seed and the tile.</summary>
    private protected bool IsMirrored(int tileX, int tileY) => (SpatialHash.Hash(_mirrorSeed, tileX, tileY) & 1UL) != 0UL;

    /// <summary>Gets how far the yard of a site reaches from its tile, each way.</summary>
    internal (int X, int Y) HalfExtent(in PlaceSite site)
    {
        RuinLayout layout = RuinLayouts.Of(this.Kind, site.Variant);
        return (layout.HalfWidth + this.Yard, layout.HalfHeight + this.Yard);
    }

    /// <summary>Gets whether the yard of a ruin of this kind covers the tile.</summary>
    internal bool IsYard(int tileX, int tileY)
    {
        (int cellX, int cellY) = this.Grid.CellOfTile(tileX, tileY);
        PlaceSite site = this.GetCell(cellX, cellY);
        return this.Covers(in site, tileX, tileY);
    }
}
