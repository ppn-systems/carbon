// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Physics.Obstacles;

namespace Carbon.Maps.Tests;

/// <summary>
/// A generated place as a player walks it: the tiles reached on foot from a start, and whether each thing of the place
/// and each person's home is reached by hand from one of them.
/// </summary>
internal sealed class GeneratedReachWorld(ChunkWorld2D world, ReachCount count, List<string> failures)
{
    private const float Size = 32f;

    private static readonly ThingReach s_door = new(4f, ReachMeasure.ToTileCentre);
    private static readonly ThingReach s_farm = new(3f, ReachMeasure.TileSquare);
    private static readonly ThingReach s_arrival = new(3f, ReachMeasure.TileSquare);

    private readonly HashSet<(int X, int Y)> _walked = [];

    /// <summary>Loads the chunks round a tile.</summary>
    public void Load(int centreX, int centreY, int radius)
    {
        for (int cy = Chunk2D.ToChunkCoord(centreY - radius); cy <= Chunk2D.ToChunkCoord(centreY + radius); cy++)
        {
            for (int cx = Chunk2D.ToChunkCoord(centreX - radius); cx <= Chunk2D.ToChunkCoord(centreX + radius); cx++)
            {
                _ = world.Chunks.GetOrCreate(cx, cy);
            }
        }
    }

    /// <summary>
    /// Walks from the tile nearest to the start: doors are opened on the way, and a step between levels is taken only
    /// with <paramref name="jumps"/>.
    /// </summary>
    public void Walk(int startX, int startY, int centreX, int centreY, int radius, bool jumps = false)
    {
        uint mask = jumps ? ~TerrainMask.Grounded : uint.MaxValue;
        Queue<(int X, int Y)> open = new();
        _walked.Clear();
        for (int ring = 0; ring <= 4 && open.Count == 0; ring++)
        {
            for (int dy = -ring; dy <= ring && open.Count == 0; dy++)
            {
                for (int dx = -ring; dx <= ring && open.Count == 0; dx++)
                {
                    if (world.NavGrid.IsWalkable(startX + dx, startY + dy))
                    {
                        open.Enqueue((startX + dx, startY + dy));
                        _walked.Add((startX + dx, startY + dy));
                    }
                }
            }
        }

        ReadOnlySpan<(int X, int Y)> sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        while (open.TryDequeue(out (int X, int Y) at))
        {
            foreach ((int dx, int dy) in sides)
            {
                (int X, int Y) next = (at.X + dx, at.Y + dy);
                if (Math.Abs(next.X - centreX) > radius || Math.Abs(next.Y - centreY) > radius || _walked.Contains(next) ||
                    !this.CanStep(at, next, mask))
                {
                    continue;
                }

                _walked.Add(next);
                open.Enqueue(next);
            }
        }
    }

    /// <summary>Gets whether the last walk came to the tile.</summary>
    public bool Reached(int x, int y) => _walked.Contains((x, y));

    /// <summary>Asks for every thing a player uses within the radius.</summary>
    public void Things(int centreX, int centreY, int radius, string place)
    {
        for (int y = centreY - radius; y <= centreY + radius; y++)
        {
            for (int x = centreX - radius; x <= centreX + radius; x++)
            {
                if (world.Buildings.TryGetStructure(x, y, out StructureTile piece) && piece.IsOccupied && !piece.IsDestroyed)
                {
                    this.Piece(x, y, piece.Type, place);
                }

                if (world.Props.TryGetPropAt(x, y, out MapProp prop) && prop.Type == MapPropKind.AncientShrine)
                {
                    this.Thing(x, y, s_door, place, nameof(MapPropKind.AncientShrine));
                }
            }
        }
    }

    /// <summary>Asks for a person where they live: spoken to from a tile walked to.</summary>
    public void Person(int x, int y, string place)
    {
        Vector2 home = Centre((x, y));
        bool found = false;
        int span = (int)MathF.Ceiling(InteractionReach.TalkPx / Size);
        for (int dy = -span; dy <= span; dy++)
        {
            for (int dx = -span; dx <= span; dx++)
            {
                if (!_walked.Contains((x + dx, y + dy)))
                {
                    continue;
                }

                Vector2 from = Centre((x + dx, y + dy));
                if (Vector2.DistanceSquared(from, home) > InteractionReach.TalkPx * InteractionReach.TalkPx)
                {
                    continue;
                }

                bool reaches = world.Hand.ReachesPoint(from, home, InteractionReach.TalkPx);
                count.Add(reaches, (x + dx, y + dy), (x, y), world);
                found |= reaches;
            }
        }

        if (!found)
        {
            failures.Add($"{place}: nobody speaks to the person at ({x}, {y})");
        }
    }

    private void Piece(int x, int y, StructureKind kind, string place)
    {
        if (kind is StructureKind.ForgeAnvil or StructureKind.Workbench or StructureKind.Stove or StructureKind.Campfire or
            StructureKind.CookingPot or StructureKind.AlchemyBench or StructureKind.WoodChest or StructureKind.CryptChest or
            StructureKind.Furnace)
        {
            this.Thing(x, y, InteractionReach.Station, place, kind.ToString());
        }
        else if (kind is StructureKind.Mailbox or StructureKind.BountyBoard or StructureKind.InnBoard or StructureKind.AirshipBalloon or
            StructureKind.CaveEntrance or StructureKind.CaveExit or StructureKind.Waystone)
        {
            this.Thing(x, y, InteractionReach.Of(kind), place, kind.ToString());
        }
        else if (kind is StructureKind.WoodDoor or StructureKind.StoneDoor or StructureKind.MetalDoor)
        {
            this.Thing(x, y, s_door, place, kind.ToString());
        }
        else if (kind == StructureKind.FarmPlot)
        {
            this.Thing(x, y, s_farm, place, kind.ToString());
        }

        if (kind is StructureKind.WoodBed or StructureKind.Waystone)
        {
            this.Arrival(x, y, place, kind);
        }
    }

    // One walkable tile, reached on foot, from which the hand reaches the thing.
    private void Thing(int x, int y, ThingReach reach, string place, string name)
    {
        bool found = false;
        int span = reach.WholeTiles + 1;
        for (int dy = -span; dy <= span; dy++)
        {
            for (int dx = -span; dx <= span; dx++)
            {
                (int X, int Y) at = (x + dx, y + dy);
                Vector2 from = Centre(at);
                if (!_walked.Contains(at) || !reach.Covers(from, Size, x, y))
                {
                    continue;
                }

                bool reaches = world.Hand.ReachesTile(from, x, y, reach);
                count.Add(reaches, at, (x, y), world);
                found |= reaches;
            }
        }

        if (!found)
        {
            failures.Add($"{place}: no hand reaches the {name} at ({x}, {y})");
        }
    }

    // A traveller is put down on a tile the bed or the waystone itself reaches.
    private void Arrival(int x, int y, string place, StructureKind kind)
    {
        for (int dy = -s_arrival.WholeTiles; dy <= s_arrival.WholeTiles; dy++)
        {
            for (int dx = -s_arrival.WholeTiles; dx <= s_arrival.WholeTiles; dx++)
            {
                if ((dx != 0 || dy != 0) && _walked.Contains((x + dx, y + dy)) &&
                    world.Hand.ReachesTile(Centre((x, y)), x + dx, y + dy, s_arrival))
                {
                    return;
                }
            }
        }

        failures.Add($"{place}: nobody arrives beside the {kind} at ({x}, {y})");
    }

    private bool CanStep((int X, int Y) from, (int X, int Y) to, uint mask)
    {
        if (world.Buildings.TryGetStructure(to.X, to.Y, out StructureTile piece) && piece.Category == StructureCategory.Door &&
            !piece.IsDestroyed)
        {
            return world.Ground.PeekTile(from.X, from.Y).HeightLevel == world.Ground.PeekTile(to.X, to.Y).HeightLevel;
        }

        if (!world.NavGrid.IsWalkable(to.X, to.Y))
        {
            return false;
        }

        // Out of a doorway the step is judged by height alone.
        return world.Buildings.TryGetStructure(from.X, from.Y, out StructureTile door) && door.Category == StructureCategory.Door
            ? world.Ground.PeekTile(from.X, from.Y).HeightLevel == world.Ground.PeekTile(to.X, to.Y).HeightLevel
            : world.NavGrid.CanTraverse(from.X, from.Y, to.X, to.Y, mask);
    }

    private static Vector2 Centre((int X, int Y) tile) => new((tile.X + 0.5f) * Size, (tile.Y + 0.5f) * Size);
}
