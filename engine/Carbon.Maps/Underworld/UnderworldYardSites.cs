// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Maps.Underworld;

/// <summary>The ruins of one kind in the underworld: each stands in a yard, which is laid level and bare.</summary>
public abstract class UnderworldYardSites : PlaceSites
{
    private protected UnderworldYardSites(ulong seed, PlaceKind kind, int cellTiles, int cellMargin, int reach, ulong salt)
        : base(seed, kind, cellTiles, cellMargin, reach, salt)
    {
    }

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

    /// <summary>
    /// Gets whether the tile lies within the walls of a ruin of this kind, the floor they stand round included and the yard
    /// outside them not. Resolves nothing: a ruin not yet resolved has no walls to be within.
    /// </summary>
    public bool IsWithinWalls(int tileX, int tileY)
    {
        (int cellX, int cellY) = this.Grid.CellOfTile(tileX, tileY);
        if (!this.TryPeekCell(cellX, cellY, out PlaceSite site))
        {
            return false;
        }

        RuinLayout layout = RuinLayouts.Of(this.Kind, site.Variant);
        return Math.Abs(tileX - site.TileX) <= layout.HalfWidth && Math.Abs(tileY - site.TileY) <= layout.HalfHeight;
    }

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
