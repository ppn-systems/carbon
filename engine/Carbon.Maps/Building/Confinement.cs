// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building;

/// <summary>
/// Whether a piece holds a player prisoner (ADR-136 D3). A player is walled in when the tiles they can walk to, with
/// every door counted as open, are a closed area of at most <see cref="RoomDetector.DefaultMaxRoomTiles"/> without a
/// ladder, cave mouth or portal. Rock, cliffs and what others built close it; water, which every hero swims, trees and
/// boulders, which can be harvested, and pieces the player may change themselves do not.
/// </summary>
internal sealed class Confinement
{
    private readonly BuildingGrid _grid;
    private readonly IConstructionEnvironment _environment;
    private readonly StructureRights _structures;
    private readonly BuildAuthority _authority;

    public Confinement(BuildingGrid grid, IConstructionEnvironment environment, StructureRights structures, BuildAuthority authority)
    {
        _grid = grid;
        _environment = environment;
        _structures = structures;
        _authority = authority;
    }

    /// <summary>
    /// Gets whether the piece on the tile is one the walled-in actor may break: solid, holding nothing, and part of what
    /// closes them in. Allocates nothing.
    /// </summary>
    public bool IsHeldBy(in BuildActor actor, int pieceX, int pieceY)
    {
        if (!_grid.TryGetStructure(pieceX, pieceY, out StructureTile piece) ||
            !piece.IsOccupied ||
            !Bars(in piece) ||
            Stores(piece.Type))
        {
            return false;
        }

        Walls walls = new(this, actor, pieceX, pieceY);
        return RoomDetector.IsAreaClosed(actor.TileX, actor.TileY, ref walls) && walls.ReachesPiece;
    }

    // A door opens, so it bars nobody who is looking for a way out.
    private static bool Bars(in StructureTile tile) => tile.IsSolid && tile.Category != StructureCategory.Door;

    private static bool Stores(StructureKind kind) =>
        kind is StructureKind.WoodChest or StructureKind.CryptChest or StructureKind.MinerCache or StructureKind.OldChest or StructureKind.SeaChest or StructureKind.Furnace;

    // Steps as movement takes them: a bridge deck carries over anything, a hero swims, and a jump climbs or drops one level.
    private AreaStep Judge(in BuildActor actor, int fromX, int fromY, int toX, int toY)
    {
        if (_grid.TryGetStructure(toX, toY, out StructureTile structure) && structure.IsOccupied)
        {
            if (structure.Type is StructureKind.CaveEntrance or StructureKind.CaveExit or StructureKind.AirshipBalloon or
                StructureKind.DeepShaft or StructureKind.DeepAscent)
            {
                return AreaStep.WayOut;
            }

            if (Bars(in structure) && !this.MayChange(actor, toX, toY))
            {
                return AreaStep.Closed;
            }
        }

        if (_grid.Bridges.IsBridgeAt(toX, toY))
        {
            return AreaStep.Open;
        }

        MapTile to = _environment.GetTerrain(toX, toY);
        if (to.IsRock)
        {
            return AreaStep.Closed;
        }

        return !_grid.Bridges.IsBridgeAt(fromX, fromY) && Math.Abs(to.HeightLevel - _environment.GetTerrain(fromX, fromY).HeightLevel) > 1
            ? AreaStep.Closed
            : AreaStep.Open;
    }

    // What the player may take down themselves holds nobody: walling oneself in against another's house gives no right.
    private bool MayChange(in BuildActor actor, int tileX, int tileY) =>
        _structures.TryResolve(tileX, tileY, out ResolvedStructure piece) &&
        _authority.Judge(actor, piece.Record.OwnerId, piece.Footprint) == BuildOutcomeCode.Ok;

    private struct Walls : IAreaBoundary
    {
        private readonly Confinement _confinement;
        private readonly BuildActor _actor;
        private readonly int _pieceX;
        private readonly int _pieceY;

        public Walls(Confinement confinement, in BuildActor actor, int pieceX, int pieceY)
        {
            _confinement = confinement;
            _actor = actor;
            _pieceX = pieceX;
            _pieceY = pieceY;
        }

        public bool ReachesPiece { get; private set; }

        public AreaStep Judge(int fromX, int fromY, int toX, int toY)
        {
            this.ReachesPiece |= toX == _pieceX && toY == _pieceY;
            return _confinement.Judge(_actor, fromX, fromY, toX, toY);
        }
    }
}
