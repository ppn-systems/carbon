// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// The pieces standing on the tiles of a world (by world tile), and the one way to change one. A change is told to the
/// parts that keep an index over the pieces (<see cref="Roofs"/>, <see cref="Lights"/>, <see cref="FiresAndTraps"/>),
/// the joints of the walls beside it follow, and the listeners hear of it last. Queries allocate nothing.
/// </summary>
public sealed class BuildingGrid
{
    /// <summary>Tile-to-cell shift of the cells the grid and its parts keep their indices by.</summary>
    internal const int LayoutCellShift = 4;

    private readonly PieceStore _pieces = new();
    private readonly LayoutStamps _layout = new();
    private readonly LayoutStamps _plan = new();
    private readonly StructureCatalog _catalog;
    private readonly WallJoints _joints;
    private readonly PieceListeners _listeners;
    private int _revision;

    /// <summary>Initializes a grid whose structures are those of <paramref name="catalog"/>.</summary>
    public BuildingGrid(StructureCatalog catalog, PieceListeners listeners)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _listeners = listeners;
        _joints = new WallJoints(_pieces, listeners.Joined);
        this.Roofs = new RoofCover(_pieces);
        this.Lights = new StructureLights(catalog);
        this.FiresAndTraps = new FireAndTrapIndex();
        this.Bridges = new BridgeDecks(_pieces, catalog);
    }

    // For the chunk import, which writes past the telling of the listeners.
    internal PieceStore Pieces => _pieces;

    internal WallJoints Joints => _joints;

    /// <summary>Gets which tiles are under a roof.</summary>
    public RoofCover Roofs { get; }

    /// <summary>Gets where the pieces give light.</summary>
    public StructureLights Lights { get; }

    /// <summary>Gets where the campfires and armed spike traps stand.</summary>
    public FireAndTrapIndex FiresAndTraps { get; }

    /// <summary>Gets where a bridge deck carries.</summary>
    public BridgeDecks Bridges { get; }

    /// <summary>Gets the number of tiles with a structure.</summary>
    public int StructureCount => _pieces.Count;

    /// <summary>Gets a counter bumped by every change of shape or state and by chunk imports, for readers that cache.</summary>
    public int Revision => Volatile.Read(ref _revision);

    /// <summary>
    /// Gets a number over the cells that cover a tile rectangle which grows exactly when the plan of one of them changes: a
    /// piece of another kind stands on a tile, one comes, goes or falls, or a tile is marked or cleared as open to the sky.
    /// A door or a furnace that changes its state, damage that leaves a piece standing and a repair leave it as it is.
    /// </summary>
    public long PlanStampOf(int minTileX, int minTileY, int maxTileX, int maxTileY) => _plan.StampOfCells(
        minTileX >> LayoutCellShift, minTileY >> LayoutCellShift, maxTileX >> LayoutCellShift, maxTileY >> LayoutCellShift);

    /// <summary>Gets which cells changed their shape, for readers that keep what they worked out per region.</summary>
    internal LayoutStamps Layout => _layout;

    /// <summary>Gets a snapshot enumerable of all placed structures and their coordinates.</summary>
    public IEnumerable<KeyValuePair<(int X, int Y), StructureTile>> PlacedStructures => _pieces.All;

    /// <summary>Gets the structure on a tile.</summary>
    public bool TryGetStructure(int worldTileX, int worldTileY, out StructureTile structureTile) =>
        _pieces.TryGet(worldTileX, worldTileY, out structureTile);

    /// <summary>Gets whether the structure on the tile bars the way.</summary>
    public bool IsSolidAt(int worldTileX, int worldTileY) => _pieces.IsSolidAt(worldTileX, worldTileY);

    /// <summary>Gets whether an intact wall or door on the tile bounds a room.</summary>
    public bool IsRoomBoundaryAt(int worldTileX, int worldTileY) => _pieces.IsRoomBoundaryAt(worldTileX, worldTileY);

    /// <summary>Gets whether any structure has been placed inside a 16x16 building cell (<c>worldTile &gt;&gt; 4</c>).</summary>
    public bool HasStructuresInCell(int cellX, int cellY) => _pieces.HasPiecesInCell(cellX, cellY);

    /// <summary>Gets whether any structure has been placed inside a chunk.</summary>
    public bool HasStructuresInChunk(int chunkX, int chunkY) => _pieces.HasPiecesInChunk(chunkX, chunkY);

    /// <summary>Marks or clears an explicit open-sky no-roof zone on the given world tile (ADR-046).</summary>
    public bool SetNoRoof(int worldTileX, int worldTileY, bool noRoof)
    {
        if (!this.Roofs.Mark(worldTileX, worldTileY, noRoof))
        {
            return false;
        }

        this.ForgetAnswers();
        this.TouchPlan(worldTileX, worldTileY);
        _listeners.NoRoofChanged?.Invoke(worldTileX, worldTileY, noRoof);
        return true;
    }

    /// <summary>Puts a kind's full-health structure on the tile, unchecked; a kind the catalog lacks is ignored.</summary>
    public void ForcePlaceStructure(int worldTileX, int worldTileY, StructureKind structureType)
    {
        if (_catalog.TryGet(structureType, out StructureDefinition definition))
        {
            this.Place(worldTileX, worldTileY, definition.CreateTile());
        }
    }

    /// <summary>Gets <see cref="FloorUnderneath.Covers"/> for a floor of this kind in the grid's catalog.</summary>
    public bool GoesUnder(StructureKind floor, in StructureTile standing) =>
        _catalog.TryGet(floor, out StructureDefinition definition) && FloorUnderneath.Covers(definition, standing);

    /// <summary>Places a given piece, unchecked, and joins the walls on and beside the tile; empty is ignored.</summary>
    public void PlaceStructure(int worldTileX, int worldTileY, in StructureTile structure)
    {
        if (structure.IsOccupied)
        {
            this.Place(worldTileX, worldTileY, structure);
        }
    }

    // The one way into the grid for a placement.
    private void Place(int worldTileX, int worldTileY, StructureTile placed)
    {
        placed = _joints.Fitted(worldTileX, worldTileY, placed);
        this.NotePlan(worldTileX, worldTileY, in placed);
        _pieces.Set(worldTileX, worldTileY, in placed);
        this.Changed(worldTileX, worldTileY, in placed, PieceEffect.Shape);
    }

    // Tells the parts what stands on a tile now; an empty tile when nothing does. Every change and every import comes here.
    internal void Tell(int worldTileX, int worldTileY, in StructureTile now)
    {
        this.Lights.Note(worldTileX, worldTileY, in now);
        this.FiresAndTraps.Note(worldTileX, worldTileY, in now);
        this.Roofs.Note(worldTileX, worldTileY, in now);
    }

    // Called before a piece is written, with what the tile will hold.
    internal void NotePlan(int worldTileX, int worldTileY, in StructureTile next)
    {
        _ = _pieces.TryGet(worldTileX, worldTileY, out StructureTile now);
        if (now.Type != next.Type || now.Category != next.Category || now.IsDestroyed != next.IsDestroyed)
        {
            this.TouchPlan(worldTileX, worldTileY);
        }
    }

    internal void TouchPlan(int worldTileX, int worldTileY) =>
        _plan.Touch(worldTileX >> LayoutCellShift, worldTileY >> LayoutCellShift);

    internal void ForgetAnswers()
    {
        this.Roofs.Forget();
        _ = Interlocked.Increment(ref _revision);
    }

    // The one step every change takes. The callback comes last: it reads the finished grid.
    private void Changed(int worldTileX, int worldTileY, in StructureTile now, PieceEffect effect)
    {
        this.Tell(worldTileX, worldTileY, in now);
        if (effect == PieceEffect.Shape)
        {
            this.ForgetAnswers();
            _layout.Touch(worldTileX >> LayoutCellShift, worldTileY >> LayoutCellShift);
            _joints.JoinBeside(worldTileX, worldTileY);
        }
        else if (effect == PieceEffect.State)
        {
            _ = Interlocked.Increment(ref _revision);
        }

        _listeners.Changed?.Invoke(worldTileX, worldTileY, now);
    }

    /// <summary>Takes a structure off its tile.</summary>
    public bool TryDemolishStructure(int worldTileX, int worldTileY)
    {
        if (!_pieces.Remove(worldTileX, worldTileY))
        {
            return false;
        }

        this.TouchPlan(worldTileX, worldTileY);
        this.Changed(worldTileX, worldTileY, StructureTile.Empty, PieceEffect.Shape);
        return true;
    }

    /// <summary>Takes durability off the structure on a tile; whether a blow is hard enough is the caller's to judge.</summary>
    public bool ApplyDamage(int worldTileX, int worldTileY, float damageAmount, out StructureTile updatedStructure)
    {
        if (!_pieces.TryGet(worldTileX, worldTileY, out StructureTile current))
        {
            updatedStructure = StructureTile.Empty;
            return false;
        }

        updatedStructure = current.ApplyDamage(damageAmount);
        this.Replace(worldTileX, worldTileY, in updatedStructure, updatedStructure.IsDestroyed ? PieceEffect.Shape : PieceEffect.Health);
        return true;
    }

    /// <summary>Restores up to <paramref name="healAmount"/> durability points on a non-destroyed structure tile.</summary>
    public bool RepairStructure(int worldTileX, int worldTileY, float healAmount, out StructureTile updatedStructure)
    {
        if (healAmount <= 0f || !_pieces.TryGet(worldTileX, worldTileY, out StructureTile current))
        {
            updatedStructure = StructureTile.Empty;
            return false;
        }

        if (!current.TryRepair(healAmount, out updatedStructure))
        {
            return false;
        }

        this.Replace(worldTileX, worldTileY, in updatedStructure, PieceEffect.Health);
        return true;
    }

    /// <summary>Explicitly sets a door's operational state (used by server auto-door open/close).</summary>
    public bool SetDoorState(int worldTileX, int worldTileY, DoorState nextState, out StructureTile updatedStructure)
    {
        _ = _pieces.TryGet(worldTileX, worldTileY, out StructureTile current);
        return this.Swing(worldTileX, worldTileY, in current, current.Category == StructureCategory.Door, nextState, out updatedStructure);
    }

    /// <summary>Lights or puts out a furnace (ADR-053): lit travels as <see cref="DoorState.Open"/>.</summary>
    public bool SetFurnaceLit(int worldTileX, int worldTileY, bool lit, out StructureTile updatedStructure)
    {
        _ = _pieces.TryGet(worldTileX, worldTileY, out StructureTile current);
        DoorState nextState = lit ? DoorState.Open : DoorState.Closed;
        return this.Swing(worldTileX, worldTileY, in current, current.Type == StructureKind.Furnace, nextState, out updatedStructure);
    }

    // A door opens or shuts, a furnace is lit or put out; "takesIt" says the piece is of the sort asked for.
    private bool Swing(int worldTileX, int worldTileY, in StructureTile current, bool takesIt, DoorState nextState, out StructureTile updated)
    {
        updated = current;
        if (!takesIt || !current.TrySwing(nextState, out updated))
        {
            return false;
        }

        this.Replace(worldTileX, worldTileY, in updated, PieceEffect.State);
        return true;
    }

    // A piece that stays on its tile and is not what it was.
    private void Replace(int worldTileX, int worldTileY, in StructureTile updated, PieceEffect effect)
    {
        this.NotePlan(worldTileX, worldTileY, in updated);
        _pieces.Set(worldTileX, worldTileY, in updated);
        this.Changed(worldTileX, worldTileY, in updated, effect);
    }
}
