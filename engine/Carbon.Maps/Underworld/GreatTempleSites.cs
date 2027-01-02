// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Underworld;

/// <summary>
/// The great temples of the Root Fire, one round each lair of its keeper (ADR-227 D10, D12). It is the one ruin that
/// stands on the ways: they run through it by its gates, where nothing is built, and its yard leads round it from one to
/// the next. Its middle is the keeper's and stays empty.
/// </summary>
public sealed class GreatTempleSites : UnderworldYardSites
{
    private const int FarthestPiece = 11;

    /// <summary>The chests a temple holds at the most, and the carved stones.</summary>
    private const int MaxOfEach = 2;

    private const ulong Salt = 0x475245415454454DUL; // "GREATTEM"

    private readonly UnderworldLairs _lairs;
    private readonly UnderworldCellResolver _cells;

    internal GreatTempleSites(ulong seed, UnderworldLairs lairs, UnderworldCellResolver cells)
        : base(seed, PlaceKind.GreatTemple, UnderworldLairs.CellTiles, CaveEntranceResolver.CellMargin,
            FarthestPiece + RuinLayouts.GreatYard, Salt)
    {
        _lairs = lairs;
        _cells = cells;
    }

    private protected override int Yard => RuinLayouts.GreatYard;

    private protected override int Candidates => 1;

    /// <inheritdoc/>
    public override void Expand(in PlaceSite site, List<VillagePlacement> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(site.TileX, site.TileY);
        UnderworldCell cell = _cells.GetCell(cellX, cellY);
        int chests = 0;
        int stones = 0;
        RuinLayout layout = RuinLayouts.Of(this.Kind, site.Variant);
        foreach (RuinPiece piece in layout.Pieces(this.IsMirrored(site.TileX, site.TileY)))
        {
            int x = site.TileX + piece.X;
            int y = site.TileY + piece.Y;
            if (MeetsAWay(in cell, x - piece.Part, y, RuinLayout.WidthOf(piece.Kind)) ||
                (piece.Kind == StructureKind.OldChest && ++chests > MaxOfEach) ||
                (piece.Kind == StructureKind.RunedStone && ++stones > MaxOfEach))
            {
                continue;
            }

            output.Add(new VillagePlacement(x, y, piece.Kind, StructureRotation.North, x - piece.Part, y, StructureKind.None));
        }
    }

    // A piece cut by a way is left out whole.
    private static bool MeetsAWay(in UnderworldCell cell, int left, int y, int width)
    {
        for (int x = left; x < left + width; x++)
        {
            if (UnderworldGround.PassesAny(in cell, new Vector2(x + 0.5f, y + 0.5f), UnderworldGround.WayHalfWidth))
            {
                return true;
            }
        }

        return false;
    }

    private protected override bool Fits(int tileX, int tileY, int pass)
    {
        (int cellX, int cellY) = this.Grid.CellOfTile(tileX, tileY);
        return _lairs.TryGet(cellX, cellY, out _);
    }

    private protected override bool TryFit(ref int tileX, ref int tileY, ref byte variant, int pass)
    {
        (int cellX, int cellY) = this.Grid.CellOfTile(tileX, tileY);
        if (!_lairs.TryGet(cellX, cellY, out (int TileX, int TileY) lair))
        {
            return false;
        }

        (tileX, tileY) = lair;
        return true;
    }
}
