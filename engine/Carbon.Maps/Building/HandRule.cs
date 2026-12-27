// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Physics.Shapes;

namespace Carbon.Maps.Building;

/// <summary>
/// What a hand reaches (ADR-174), asked by the server's checks and the client's predictions alike: what is near enough
/// and in the same room and on the same level. The thing's own tile is never in its way. Loads nothing and allocates
/// nothing.
/// </summary>
public sealed class HandRule
{
    // How far into the thing's tile its level is read, as a part of a tile: its edge belongs to two.
    private const float InsidePart = 1f / 256f;

    private readonly RayTerrain _terrain;
    private readonly WorldRaycast _walk;

    internal HandRule(RayTerrain terrain, WorldRaycast walk)
    {
        _terrain = terrain;
        _walk = walk;
    }

    private float TileSize => _terrain.Ground.TileSize;

    /// <summary>Gets whether a hand at <paramref name="from"/> reaches the thing on a tile.</summary>
    public bool ReachesTile(Vector2 from, int tileX, int tileY, ThingReach reach)
    {
        // The level of the thing's tile is read just inside it, at the side the hand comes from.
        float size = this.TileSize;
        Vector2 inset = new(size * InsidePart);
        Vector2 corner = new(tileX * size, tileY * size);
        return reach.Covers(from, size, tileX, tileY) &&
            this.IsOpen(from, tileX, tileY, Vector2.Clamp(from, corner + inset, corner + new Vector2(size) - inset));
    }

    /// <summary>
    /// Gets whether a hand at <paramref name="from"/> reaches a person or a thing that lies at a point: judged by the
    /// tile they are on, on the level they stand.
    /// </summary>
    public bool ReachesPoint(Vector2 from, Vector2 point, float radius) =>
        Vector2.DistanceSquared(from, point) <= radius * radius &&
        this.IsOpen(from, (int)MathF.Floor(point.X / this.TileSize), (int)MathF.Floor(point.Y / this.TileSize), point);

    /// <summary>
    /// Finds the nearest intact piece of either kind that a hand at <paramref name="from"/> reaches (pass
    /// <paramref name="first"/> again for one kind).
    /// </summary>
    public bool TryFindPiece(Vector2 from, StructureKind first, StructureKind second, ThingReach reach, out int tileX, out int tileY)
    {
        int ownX = (int)MathF.Floor(from.X / this.TileSize);
        int ownY = (int)MathF.Floor(from.Y / this.TileSize);
        int span = reach.WholeTiles + 1;
        int best = int.MaxValue;
        tileX = 0;
        tileY = 0;
        for (int dy = -span; dy <= span; dy++)
        {
            for (int dx = -span; dx <= span; dx++)
            {
                int distance = (dx * dx) + (dy * dy);
                if (distance < best && this.IsPiece(ownX + dx, ownY + dy, first, second) &&
                    this.ReachesTile(from, ownX + dx, ownY + dy, reach))
                {
                    best = distance;
                    tileX = ownX + dx;
                    tileY = ownY + dy;
                }
            }
        }

        return best != int.MaxValue;
    }

    /// <summary>
    /// Gets whether a hand reaches an intact piece of the kind on the named tile or on one beside it. The tile the piece
    /// is found on is the one judged.
    /// </summary>
    public bool ReachesBeside(Vector2 from, int tileX, int tileY, StructureKind kind, ThingReach reach)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (this.IsPiece(tileX + dx, tileY + dy, kind, kind) && this.ReachesTile(from, tileX + dx, tileY + dy, reach))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // ADR-174 D8: a cavern lays the floor round its crypt chest a level up or down and builds no ramp to it.
    private int StepsForgiven(int tileX, int tileY) =>
        _terrain.Pieces.TryGet(tileX, tileY, out StructureTile piece) && piece.Type is StructureKind.CryptChest or StructureKind.MinerCache ? 1 : 0;

    private bool IsPiece(int x, int y, StructureKind first, StructureKind second) =>
        _terrain.Pieces.TryGet(x, y, out StructureTile piece) && piece.IsOccupied && !piece.IsDestroyed &&
        (piece.Type == first || piece.Type == second);

    // The line to the nearest point of the thing's tile, up to where it enters. The step into the tile counts; what
    // stands on it does not.
    private bool IsOpen(Vector2 from, int tileX, int tileY, Vector2 stands)
    {
        float size = this.TileSize;
        (int X, int Y) start = ((int)MathF.Floor(from.X / size), (int)MathF.Floor(from.Y / size));
        if (start == (tileX, tileY))
        {
            return true;
        }

        (int X, int Y) toward = (Math.Sign(start.X - tileX), Math.Sign(start.Y - tileY));
        RayLevels levels = new(_terrain, from, stands, this.StepsForgiven(tileX, tileY));
        HandBarrier barrier = new(_terrain, levels, start, (tileX, tileY), toward);
        Vector2 corner = new(tileX * size, tileY * size);
        Vector2 line = Vector2.Clamp(from, corner, corner + new Vector2(size)) - from;
        float length = line.Length();
        if (length > 0f)
        {
            Ray2D ray = new(from, line, length);
            if (_walk.IsClosed(in ray, barrier))
            {
                return false;
            }
        }

        // The tile the line ends on, before the thing's.
        int beforeX = tileX + toward.X;
        int beforeY = tileY + toward.Y;
        if (toward.X == 0 || toward.Y == 0)
        {
            return !levels.Steps(beforeX, beforeY, tileX, tileY);
        }

        // A thing that lies across is reached at its corner: round either of the two tiles beside it.
        return (!barrier.ClosesStep(beforeX, beforeY, beforeX, tileY) && !levels.Steps(beforeX, tileY, tileX, tileY)) ||
            (!barrier.ClosesStep(beforeX, beforeY, tileX, beforeY) && !levels.Steps(tileX, beforeY, tileX, tileY));
    }
}
