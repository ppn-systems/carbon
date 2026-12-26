// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building;

/// <summary>
/// The pieces standing on the tiles of a world, and the one way to change one. A change is told to the parts that keep an
/// index over the pieces (<see cref="Roofs"/>, <see cref="Lights"/>, <see cref="FiresAndTraps"/>), the joints of the
/// walls beside it follow, and the callbacks hear of it last. Zero heap allocations during gameplay queries.
/// </summary>
public sealed class BuildingGrid
{
    /// <summary>Tile-to-cell shift of the cells the grid and its parts keep their indices by.</summary>
    internal const int LayoutCellShift = 4;

    private readonly ConcurrentDictionary<(int X, int Y), StructureTile> _structures = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _structureCells = new();
    private readonly LayoutStamps _layout = new();
    private readonly StructureCatalog _catalog;
    private readonly WallJoints _joints;
    private readonly Action<int, int, StructureTile>? _onStructureChanged;
    private readonly Action<int, int, bool>? _onNoRoofChanged;
    private int _revision;
    private int _structureCount;

    /// <summary>Initializes a standalone grid whose structures are those of <paramref name="catalog"/>.</summary>
    /// <param name="catalog">The structures of the world.</param>
    public BuildingGrid(StructureCatalog catalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _joints = new WallJoints(_structures, onJoined: null);
        this.Roofs = new RoofCover(this);
        this.Lights = new StructureLights(catalog);
        this.FiresAndTraps = new FireAndTrapIndex();
        this.Bridges = new BridgeDecks(this, catalog);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildingGrid"/> class wired to delta synchronization callbacks.
    /// </summary>
    internal BuildingGrid(
        StructureCatalog catalog,
        Action<int, int, StructureTile>? onStructureChanged,
        Action<int, int, WallConnectivityMask>? onConnectivityUpdated = null,
        Action<int, int, bool>? onNoRoofChanged = null)
        : this(catalog)
    {
        _onStructureChanged = onStructureChanged;
        _joints = new WallJoints(_structures, onConnectivityUpdated);
        _onNoRoofChanged = onNoRoofChanged;
    }

    // What the grid tells a change to.
    private enum Effect
    {
        // Durability only: nothing that is derived from the piece moves.
        Health,

        // A door swung or a furnace lit: the piece stands where it stood.
        State,

        // A piece came, went or fell: rooms, roofs and the joints of the walls beside it may change.
        Shape,
    }

    /// <summary>Gets which tiles are under a roof.</summary>
    public RoofCover Roofs { get; }

    /// <summary>Gets where the pieces give light.</summary>
    public StructureLights Lights { get; }

    /// <summary>Gets where the campfires and armed spike traps stand.</summary>
    public FireAndTrapIndex FiresAndTraps { get; }

    /// <summary>Gets where a bridge deck carries.</summary>
    public BridgeDecks Bridges { get; }

    /// <summary>Gets the number of tiles with a structure.</summary>
    public int StructureCount => Volatile.Read(ref _structureCount);

    /// <summary>
    /// Gets a counter bumped by every change to the set or shape of structures (placement, removal, destruction, door
    /// toggles, chunk imports). Lets readers such as the roof renderer cache room detection.
    /// </summary>
    public int Revision => Volatile.Read(ref _revision);

    /// <summary>Gets which cells changed their shape, for readers that keep what they worked out per region.</summary>
    internal LayoutStamps Layout => _layout;

    /// <summary>
    /// Gets a snapshot enumerable of all placed structures and their coordinates.
    /// </summary>
    public IEnumerable<KeyValuePair<(int X, int Y), StructureTile>> PlacedStructures => _structures;

    /// <summary>Gets the structure on a tile.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="structureTile">The structure.</param>
    /// <returns><see langword="true"/> when the tile holds one.</returns>
    public bool TryGetStructure(int worldTileX, int worldTileY, out StructureTile structureTile)
    {
        if (Volatile.Read(ref _structureCount) == 0)
        {
            structureTile = StructureTile.Empty;
            return false;
        }

        return _structures.TryGetValue((worldTileX, worldTileY), out structureTile);
    }

    /// <summary>Gets whether the structure on the tile bars the way.</summary>
    public bool IsSolidAt(int worldTileX, int worldTileY) =>
        this.TryGetStructure(worldTileX, worldTileY, out StructureTile structure) && structure.IsSolid;

    /// <summary>
    /// Evaluates whether a structure at (worldTileX, worldTileY) forms a room perimeter boundary (intact wall or door).
    /// </summary>
    public bool IsRoomBoundaryAt(int worldTileX, int worldTileY) =>
        this.TryGetStructure(worldTileX, worldTileY, out StructureTile structure) &&
        !structure.IsDestroyed &&
        (structure.Category is StructureCategory.Wall or StructureCategory.Door);

    /// <summary>
    /// Gets whether any structure has been placed inside the 16x16 building cell (<paramref name="cellX"/>, <paramref name="cellY"/>).
    /// </summary>
    /// <param name="cellX">Cell X coordinate (<c>worldTileX &gt;&gt; 4</c>).</param>
    /// <param name="cellY">Cell Y coordinate (<c>worldTileY &gt;&gt; 4</c>).</param>
    /// <returns><see langword="true"/> when at least one structure has been recorded in the cell.</returns>
    public bool HasStructuresInCell(int cellX, int cellY) => _structureCells.ContainsKey((cellX, cellY));

    /// <summary>Marks or clears an explicit open-sky no-roof zone on the given world tile (ADR-046).</summary>
    public bool SetNoRoof(int worldTileX, int worldTileY, bool noRoof)
    {
        if (!this.Roofs.Mark(worldTileX, worldTileY, noRoof))
        {
            return false;
        }

        this.ForgetAnswers();
        _onNoRoofChanged?.Invoke(worldTileX, worldTileY, noRoof);
        return true;
    }

    /// <summary>
    /// Puts the catalog's full-health structure of a kind on the tile, without foundation validation. A kind the catalog
    /// does not know is ignored.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="structureType">The kind to place.</param>
    public void ForcePlaceStructure(int worldTileX, int worldTileY, StructureKind structureType)
    {
        if (_catalog.TryGet(structureType, out StructureDefinition definition))
        {
            this.Place(worldTileX, worldTileY, definition.CreateTile());
        }
    }

    /// <summary>
    /// Places a fully specified structure tile (e.g. a completed construction built from a data-driven definition)
    /// without foundation validation, recomputing wall autotiling for the tile and its neighbors.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="structure">The structure to place; an empty tile is ignored.</param>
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
        this.Store(worldTileX, worldTileY, in placed);
        this.Changed(worldTileX, worldTileY, in placed, Effect.Shape);
    }

    // Adds or replaces the tile.
    private void Store(int worldTileX, int worldTileY, in StructureTile tile)
    {
        if (_structures.TryAdd((worldTileX, worldTileY), tile))
        {
            _ = Interlocked.Increment(ref _structureCount);
        }
        else
        {
            _structures[(worldTileX, worldTileY)] = tile;
        }

        _structureCells[(worldTileX >> LayoutCellShift, worldTileY >> LayoutCellShift)] = 1;
    }

    private bool Remove(int worldTileX, int worldTileY)
    {
        if (!_structures.TryRemove((worldTileX, worldTileY), out _))
        {
            return false;
        }

        _ = Interlocked.Decrement(ref _structureCount);
        return true;
    }

    // Tells the parts what stands on a tile now; an empty tile when nothing does. Every change and every import comes here.
    private void Tell(int worldTileX, int worldTileY, in StructureTile now)
    {
        this.Lights.Note(worldTileX, worldTileY, in now);
        this.FiresAndTraps.Note(worldTileX, worldTileY, in now);
        this.Roofs.Note(worldTileX, worldTileY, in now);
    }

    private void ForgetAnswers()
    {
        this.Roofs.Forget();
        _ = Interlocked.Increment(ref _revision);
    }

    // The one step every change takes. The callback comes last: it reads the finished grid.
    private void Changed(int worldTileX, int worldTileY, in StructureTile now, Effect effect)
    {
        this.Tell(worldTileX, worldTileY, in now);
        if (effect == Effect.Shape)
        {
            this.ForgetAnswers();
            _layout.Touch(worldTileX >> LayoutCellShift, worldTileY >> LayoutCellShift);
            _joints.JoinBeside(worldTileX, worldTileY);
        }
        else if (effect == Effect.State)
        {
            _ = Interlocked.Increment(ref _revision);
        }

        _onStructureChanged?.Invoke(worldTileX, worldTileY, now);
    }

    /// <summary>Takes a structure off its tile.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> when one stood there.</returns>
    public bool TryDemolishStructure(int worldTileX, int worldTileY)
    {
        if (!this.Remove(worldTileX, worldTileY))
        {
            return false;
        }

        this.Changed(worldTileX, worldTileY, StructureTile.Empty, Effect.Shape);
        return true;
    }

    /// <summary>Takes durability off the structure on a tile; whether a blow is hard enough is the caller's to judge.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="damageAmount">The durability to take.</param>
    /// <param name="updatedStructure">The structure after the blow.</param>
    /// <returns><see langword="true"/> when the tile holds a structure.</returns>
    public bool ApplyDamage(int worldTileX, int worldTileY, float damageAmount, out StructureTile updatedStructure)
    {
        if (!_structures.TryGetValue((worldTileX, worldTileY), out StructureTile current))
        {
            updatedStructure = StructureTile.Empty;
            return false;
        }

        updatedStructure = current.ApplyDamage(damageAmount);
        _structures[(worldTileX, worldTileY)] = updatedStructure;
        this.Changed(worldTileX, worldTileY, in updatedStructure, updatedStructure.IsDestroyed ? Effect.Shape : Effect.Health);
        return true;
    }

    /// <summary>
    /// Restores up to <paramref name="healAmount"/> durability points on a non-destroyed structure tile.
    /// </summary>
    public bool RepairStructure(int worldTileX, int worldTileY, float healAmount, out StructureTile updatedStructure)
    {
        if (healAmount <= 0f || !_structures.TryGetValue((worldTileX, worldTileY), out StructureTile current))
        {
            updatedStructure = StructureTile.Empty;
            return false;
        }

        if (current.IsDestroyed || current.CurrentDurability >= current.MaxDurability)
        {
            updatedStructure = current;
            return false;
        }

        float restored = MathF.Min(current.MaxDurability, current.CurrentDurability + healAmount);
        updatedStructure = current with
        {
            Destructibility = current.Destructibility with { CurrentDurability = restored }
        };
        _structures[(worldTileX, worldTileY)] = updatedStructure;
        this.Changed(worldTileX, worldTileY, in updatedStructure, Effect.Health);
        return true;
    }

    /// <summary>
    /// Explicitly sets a door's operational state (used by server auto-door open/close).
    /// </summary>
    public bool SetDoorState(int worldTileX, int worldTileY, DoorState nextState, out StructureTile updatedStructure)
    {
        if (!_structures.TryGetValue((worldTileX, worldTileY), out StructureTile current) ||
            current.Category != StructureCategory.Door ||
            current.IsDestroyed ||
            current.DoorState == nextState)
        {
            updatedStructure = current;
            return false;
        }

        updatedStructure = current.WithDoorState(nextState);
        _structures[(worldTileX, worldTileY)] = updatedStructure;
        this.Changed(worldTileX, worldTileY, in updatedStructure, Effect.State);
        return true;
    }

    /// <summary>
    /// Lights or puts out a furnace (ADR-053): its lit state travels in <see cref="StructureTile.DoorState"/>
    /// (<see cref="DoorState.Open"/> = lit), so the existing structure replication and open-shape art carry it.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="lit">Whether the furnace burns.</param>
    /// <param name="updatedStructure">The furnace after the change.</param>
    /// <returns><see langword="true"/> when the tile holds an intact furnace whose lit state changed.</returns>
    public bool SetFurnaceLit(int worldTileX, int worldTileY, bool lit, out StructureTile updatedStructure)
    {
        DoorState nextState = lit ? DoorState.Open : DoorState.Closed;
        if (!_structures.TryGetValue((worldTileX, worldTileY), out StructureTile current) ||
            current.Type != StructureKind.Furnace ||
            current.IsDestroyed ||
            current.DoorState == nextState)
        {
            updatedStructure = current;
            return false;
        }

        updatedStructure = current.WithDoorState(nextState);
        _structures[(worldTileX, worldTileY)] = updatedStructure;
        this.Changed(worldTileX, worldTileY, in updatedStructure, Effect.State);
        return true;
    }

    /// <summary>
    /// Replaces all constructed structures inside the specified chunk with the imported chunk delta state
    /// and stitches wall connectivity along the chunk boundary without firing mutation callbacks.
    /// </summary>
    internal void ApplyChunkStructures(int chunkX, int chunkY, IReadOnlyDictionary<int, StructureTile> structures)
    {
        int cellBaseX = chunkX * 2;
        int cellBaseY = chunkY * 2;
        if (structures.Count == 0 &&
            !this.HasStructuresInCell(cellBaseX, cellBaseY) &&
            !this.HasStructuresInCell(cellBaseX + 1, cellBaseY) &&
            !this.HasStructuresInCell(cellBaseX, cellBaseY + 1) &&
            !this.HasStructuresInCell(cellBaseX + 1, cellBaseY + 1))
        {
            return;
        }

        for (int cellY = 0; cellY < 2; cellY++)
        {
            for (int cellX = 0; cellX < 2; cellX++)
            {
                _layout.Touch(cellBaseX + cellX, cellBaseY + cellY);
            }
        }

        this.ForgetAnswers();
        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;

        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                if (structures.TryGetValue((ly * Chunk2D.Size) + lx, out StructureTile incoming) && incoming.IsOccupied)
                {
                    this.Store(baseX + lx, baseY + ly, in incoming);
                    this.Tell(baseX + lx, baseY + ly, in incoming);
                }
                else
                {
                    _ = this.Remove(baseX + lx, baseY + ly);
                    this.Tell(baseX + lx, baseY + ly, StructureTile.Empty);
                }
            }
        }

        for (int ly = -1; ly <= Chunk2D.Size; ly++)
        {
            for (int lx = -1; lx <= Chunk2D.Size; lx++)
            {
                _ = _joints.TryJoin(baseX + lx, baseY + ly, out _);
            }
        }
    }

    internal void ApplyChunkNoRoof(int chunkX, int chunkY, IReadOnlyCollection<int> noRoofLocalIndices)
    {
        if (this.Roofs.ImportMarks(chunkX, chunkY, noRoofLocalIndices))
        {
            this.ForgetAnswers();
        }
    }
}
