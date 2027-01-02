// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Underworld;

/// <summary>
/// The ruins of the underworld (ADR-227 D12). Each lies beside a way, with its yard reaching onto it, so that one always
/// walks in; nothing of it stands on a way, and it keeps off the lakes, the pools of lava and the floor round a hub. Four of its cells make one cell of the
/// underworld, whose small record is all it is placed by.
/// </summary>
public sealed class UnderworldRuinSites : UnderworldYardSites
{
    /// <summary>Edge of a ruin's cell in tiles.</summary>
    public const int Cell = CaveEntranceResolver.CellSize / 2;

    private const int Margin = 12;
    private const int HubClear = UnderworldGround.LandingTiles + 2;
    private const ulong HomeSalt = 0x484F4D45534C4654UL; // "HOMESLFT"
    private const ulong CampSalt = 0x43414D50464952UL; // "CAMPFIR"
    private const ulong TempleSalt = 0x524F4F5446495245UL; // "ROOTFIRE"

    private readonly UnderworldCellResolver _cells;
    private readonly UnderworldLakes _lakes;
    private readonly UnderworldRegions _regions;
    private readonly ulong _seed;
    private readonly UnderworldYardSites[] _others;

    internal UnderworldRuinSites(
        ulong seed, PlaceKind kind, UnderworldCellResolver cells, UnderworldLakes lakes, UnderworldRegions regions,
        params UnderworldYardSites[] others)
        : base(seed, kind, Cell, Margin, WidestReach, SaltOf(kind))
    {
        _seed = seed ^ SaltOf(kind);
        _cells = cells;
        _lakes = lakes;
        _regions = regions;
        _others = others;
    }

    private const int WidestReach = 5;

    private protected override int Yard => RuinLayouts.Yard;

    /// <inheritdoc/>
    public override void Expand(in PlaceSite site, List<VillagePlacement> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        RuinLayout layout = RuinLayouts.Of(this.Kind, site.Variant);
        foreach (RuinPiece piece in layout.Pieces(this.IsMirrored(site.TileX, site.TileY)))
        {
            int x = site.TileX + piece.X;
            int y = site.TileY + piece.Y;
            output.Add(new VillagePlacement(x, y, piece.Kind, StructureRotation.North, x - piece.Part, y, StructureKind.None));
        }
    }

    private protected override int Candidates => 48;

    // A share of the cells have none: homes are the commonest, temples the rarest.
    private protected override bool Fits(int tileX, int tileY, int pass)
    {
        (int cellX, int cellY) = this.Grid.CellOfTile(tileX, tileY);
        ulong share = this.Kind == PlaceKind.LeftHome ? 60UL : this.Kind == PlaceKind.MinersCamp ? 35UL : 20UL;
        return SpatialHash.Hash(_seed, cellX, cellY) % 100UL < share;
    }

    private protected override bool TryFit(ref int tileX, ref int tileY, ref byte variant, int pass)
    {
        if (!this.Fits(tileX, tileY, pass))
        {
            return false;
        }

        (int ownX, int ownY) = this.Grid.CellOfTile(tileX, tileY);
        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(tileX, tileY);
        UnderworldCell cell = _cells.GetCell(cellX, cellY);
        DeterministicRandom rng = new(SpatialHash.Hash(_seed, tileX, tileY));
        UnderworldWay way = cell.Ways[rng.NextInt(0, cell.Ways.Length)];
        (Vector2 point, Vector2 along) = way.At(rng.NextInt(0, UnderworldWay.Lengths));
        float length = along.Length();
        if (length <= 0f)
        {
            return false;
        }

        Vector2 across = new Vector2(-along.Y, along.X) / length * (rng.NextInt(0, 2) == 0 ? -1f : 1f);
        RuinLayout layout = RuinLayouts.Of(this.Kind, variant);
        int halfX = layout.HalfWidth + RuinLayouts.Yard;
        int halfY = layout.HalfHeight + RuinLayouts.Yard;

        // Just so far off that the yard's near side lies on the way.
        Vector2 middle = point + (across * ((halfX * MathF.Abs(across.X)) + (halfY * MathF.Abs(across.Y)) + 1f));
        int x = (int)MathF.Floor(middle.X);
        int y = (int)MathF.Floor(middle.Y);
        if (this.Grid.CellOfTile(x - halfX, y - halfY) != (ownX, ownY) ||
            this.Grid.CellOfTile(x + halfX, y + halfY) != (ownX, ownY) ||
            (Math.Abs(x - cell.HubX) <= halfX + HubClear && Math.Abs(y - cell.HubY) <= halfY + HubClear) ||
            !ReachesAWay(in cell, x, y, halfX, halfY) ||
            !LeavesTheWaysOpen(in cell, layout.Pieces(this.IsMirrored(x, y)), x, y) ||
            this.MeetsAnother(x, y, halfX, halfY) ||
            this.LiesInALake(x, y, halfX, halfY))
        {
            return false;
        }

        tileX = x;
        tileY = y;
        return true;
    }

    private static bool ReachesAWay(in UnderworldCell cell, int x, int y, int halfX, int halfY)
    {
        for (int dy = -halfY; dy <= halfY; dy++)
        {
            for (int dx = -halfX; dx <= halfX; dx++)
            {
                if ((Math.Abs(dx) == halfX || Math.Abs(dy) == halfY) &&
                    UnderworldGround.PassesAny(in cell, new Vector2(x + dx + 0.5f, y + dy + 0.5f), UnderworldGround.WayHalfWidth - 1f))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool LeavesTheWaysOpen(in UnderworldCell cell, ReadOnlySpan<RuinPiece> pieces, int x, int y)
    {
        foreach (RuinPiece piece in pieces)
        {
            if (UnderworldGround.PassesAny(in cell, new Vector2(x + piece.X + 0.5f, y + piece.Y + 0.5f), UnderworldGround.WayHalfWidth))
            {
                return false;
            }
        }

        return true;
    }

    // A ruin lies wholly in its own cell, and each kind's cells hold whole ones of it: only the site of the cell the ruin
    // lies in can touch it.
    private bool MeetsAnother(int x, int y, int halfX, int halfY)
    {
        foreach (UnderworldYardSites others in _others)
        {
            (int cellX, int cellY) = others.Grid.CellOfTile(x, y);
            PlaceSite other = others.GetCell(cellX, cellY);
            if (!other.Exists)
            {
                continue;
            }

            (int otherX, int otherY) = others.HalfExtent(in other);
            if (Math.Abs(x - other.TileX) <= halfX + otherX && Math.Abs(y - other.TileY) <= halfY + otherY)
            {
                return true;
            }
        }

        return false;
    }

    private static ulong SaltOf(PlaceKind kind) =>
        kind == PlaceKind.LeftHome ? HomeSalt : kind == PlaceKind.MinersCamp ? CampSalt : TempleSalt;

    private bool LiesInALake(int x, int y, int halfX, int halfY)
    {
        for (int dy = -halfY; dy <= halfY; dy++)
        {
            for (int dx = -halfX; dx <= halfX; dx++)
            {
                UnderworldRegion region = _regions.RegionAt(x + dx, y + dy, out float seaBorder);
                if (_lakes.TryGet(x + dx, y + dy, region, seaBorder, out _))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
