// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// What a terrain mesh draws of a tile, and how far a change of it reaches. Damage that leaves a structure standing,
/// and its owner, are not drawn.
/// </summary>
internal readonly struct TileDrawing
{
    private readonly (StructureKind, DoorState, bool, StructureKind, StructureRotation, byte, byte) _picture;
    private readonly bool _supportsRoof;
    private readonly bool _isRunPiece;
    private readonly bool _standsOnRunPiece;

    private TileDrawing(bool occupied, in StructureTile tile, in StructureRecord record, bool closesRoom, bool supportsRoof)
    {
        _picture = (occupied ? tile.Type : StructureKind.None,
            occupied ? tile.DoorState : default,
            occupied && tile.IsDestroyed,
            record.FloorBeneath,
            record.Rotation,
            record.AnchorOffsetX,
            record.AnchorOffsetY);
        this.ClosesRoom = closesRoom;
        _supportsRoof = supportsRoof;
        _isRunPiece = occupied && IsReadAlongRuns(tile.Type);
        // Furniture on a bridge keeps the bridge beneath it, and the run is read through it.
        _standsOnRunPiece = IsReadAlongRuns(record.FloorBeneath);
    }

    /// <summary>Gets whether the tile bounds a room.</summary>
    public bool ClosesRoom { get; }

    /// <summary>Gets what the client's world draws on a tile now.</summary>
    public static TileDrawing Read(ChunkWorld2D world, int tileX, int tileY)
    {
        bool occupied = world.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) && tile.IsOccupied;
        _ = world.Records.TryGetRecord(tileX, tileY, out StructureRecord record);
        return new TileDrawing(
            occupied, in tile, in record,
            world.Buildings.IsRoomBoundaryAt(tileX, tileY), world.Buildings.Roofs.SupportsRoofAt(tileX, tileY));
    }

    /// <summary>Gets what a tile will draw once it holds what the server sent.</summary>
    public static TileDrawing Of(bool occupied, in StructureTile tile, in StructureRecord record) =>
        new(occupied, in tile, in record, occupied && tile.ClosesRoom(), occupied && tile.SupportsRoof);

    public bool LooksAs(in TileDrawing other) => _picture == other._picture;

    /// <summary>
    /// Gets how many tiles around the change shows in. Walls, floors and doors join across a border, the roof tint
    /// reaches further, and chest halves and bridge direction are read along whole runs. A door or furnace that only
    /// changes its state leaves the run beneath it as it was.
    /// </summary>
    public int ReachTo(in TileDrawing after) =>
        _isRunPiece || after._isRunPiece ||
        ((_standsOnRunPiece || after._standsOnRunPiece) && !this.DiffersOnlyInState(in after)) ? Chunk2D.Size
        : _supportsRoof != after._supportsRoof ? RoomDetector.RoofTintReach
        : 1;

    private bool DiffersOnlyInState(in TileDrawing after) => (_picture with { Item2 = after._picture.Item2 }) == after._picture;

    private static bool IsReadAlongRuns(StructureKind kind) => kind is StructureKind.WoodChest or StructureKind.WoodBridge;
}
