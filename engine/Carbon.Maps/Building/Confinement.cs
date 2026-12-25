// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building;

/// <summary>
/// Whether a piece holds a player prisoner (ADR-136 D3). A player is walled in when the tiles they can walk to, with
/// every door counted as open, are a closed area of at most <see cref="RoomDetector.DefaultMaxRoomTiles"/> without a
/// ladder, cave mouth or portal. Structures and rock close it; trees and boulders, which can be harvested, do not.
/// </summary>
internal sealed class Confinement
{
    private readonly BuildingGrid _grid;
    private readonly IConstructionEnvironment _environment;

    public Confinement(BuildingGrid grid, IConstructionEnvironment environment)
    {
        _grid = grid;
        _environment = environment;
    }

    /// <summary>
    /// Gets whether the piece on the tile is one a walled-in player at the given tile may break: solid, holding nothing,
    /// and part of what closes them in. Allocates nothing.
    /// </summary>
    public bool IsHeldBy(int playerTileX, int playerTileY, int pieceX, int pieceY)
    {
        if (!_grid.TryGetStructure(pieceX, pieceY, out StructureTile piece) ||
            !piece.IsOccupied ||
            !Bars(in piece) ||
            Stores(piece.Type))
        {
            return false;
        }

        Walls walls = new(this, pieceX, pieceY);
        return RoomDetector.IsAreaClosed(playerTileX, playerTileY, ref walls) && walls.ReachesPiece;
    }

    // A door opens, so it bars nobody who is looking for a way out.
    private static bool Bars(in StructureTile tile) => tile.IsSolid && tile.Category != StructureCategory.Door;

    private static bool Stores(StructureKind kind) =>
        kind is StructureKind.WoodChest or StructureKind.CryptChest or StructureKind.Furnace;

    private AreaStep Judge(int fromX, int fromY, int toX, int toY)
    {
        bool isDeck = false;
        if (_grid.TryGetStructure(toX, toY, out StructureTile structure) && structure.IsOccupied)
        {
            if (structure.Type is StructureKind.CaveEntrance or StructureKind.CaveExit or StructureKind.AirshipBalloon)
            {
                return AreaStep.WayOut;
            }

            if (Bars(in structure))
            {
                return AreaStep.Closed;
            }

            isDeck = structure.Category == StructureCategory.Floor && structure.MoveSpeedMultiplier > 0f;
        }

        if (isDeck)
        {
            return AreaStep.Open;
        }

        MapTile to = _environment.GetTerrain(toX, toY);
        MapTile from = _environment.GetTerrain(fromX, fromY);

        // A jump climbs or drops one level; a greater step is a cliff.
        return to.IsSolid || Math.Abs(to.HeightLevel - from.HeightLevel) > 1 ? AreaStep.Closed : AreaStep.Open;
    }

    private struct Walls : IAreaBoundary
    {
        private readonly Confinement _confinement;
        private readonly int _pieceX;
        private readonly int _pieceY;

        public Walls(Confinement confinement, int pieceX, int pieceY)
        {
            _confinement = confinement;
            _pieceX = pieceX;
            _pieceY = pieceY;
        }

        public bool ReachesPiece { get; private set; }

        public AreaStep Judge(int fromX, int fromY, int toX, int toY)
        {
            this.ReachesPiece |= toX == _pieceX && toY == _pieceY;
            return _confinement.Judge(fromX, fromY, toX, toY);
        }
    }
}
