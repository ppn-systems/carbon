// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Streaming;

/// <summary>
/// What stands between a hand and what it wants (ADR-174): rock and the void, a wall, a door and a step in height.
/// Furniture, stations, trunks, boulders and water do not. The tile the hand is in never closes, and the tiles the line
/// ends at are left to the one who asks.
/// </summary>
internal readonly struct HandBarrier : IRayBarrier
{
    private readonly RayTerrain _terrain;
    private readonly RayLevels _levels;
    private readonly (int X, int Y) _start;
    private readonly (int X, int Y) _target;
    private readonly (int X, int Y) _toward;
    private readonly bool _inDoorway;

    /// <param name="terrain">What is read.</param>
    /// <param name="levels">The levels of the line.</param>
    /// <param name="start">The tile the hand is in.</param>
    /// <param name="target">The tile of the thing.</param>
    /// <param name="toward">On either axis, on which side of the thing's tile the hand is: -1, 0 or 1.</param>
    public HandBarrier(RayTerrain terrain, RayLevels levels, (int X, int Y) start, (int X, int Y) target, (int X, int Y) toward)
    {
        _terrain = terrain;
        _levels = levels;
        _start = start;
        _target = target;
        _toward = toward;
        _inDoorway = terrain.Pieces.TryGet(start.X, start.Y, out StructureTile piece) &&
            !piece.IsDestroyed && piece.Category == StructureCategory.Door;
    }

    public static bool PassesCorners => true;

    public bool Closes(int fromX, int fromY, int x, int y) =>
        (x, y) != _start && !this.IsPastTheLine(x, y) && this.ClosesStep(fromX, fromY, x, y);

    /// <summary>Gets whether the way from a tile into the one beside it is closed: by what stands on it or by a step.</summary>
    public bool ClosesStep(int fromX, int fromY, int x, int y) =>
        ((x, y) != _start && this.Fills(x, y)) || _levels.Steps(fromX, fromY, x, y);

    // The line ends on the edge or the corner of the thing's tile: rounding may walk it into a tile that shares it.
    private bool IsPastTheLine(int x, int y) => (_toward.X != 0 && x == _target.X) || (_toward.Y != 0 && y == _target.Y);

    // Rock, or a wall or door. Who stands in an open doorway looks through open doors.
    private bool Fills(int x, int y)
    {
        if (_terrain.Pieces.TryGet(x, y, out StructureTile piece) && piece.ClosesRoom() &&
            !(_inDoorway && piece.Category == StructureCategory.Door && piece.DoorState != DoorState.Closed))
        {
            return true;
        }

        return !_terrain.Decks.IsBridgeAt(x, y) && _terrain.Ground.PeekTile(x, y).IsRock;
    }
}
