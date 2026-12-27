// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Tests;

/// <summary>
/// Pairs of a tile walked to and a thing within its distance: how many the hand grants, and of those it refuses, what
/// stands between.
/// </summary>
internal sealed class ReachCount
{
    private const float Size = 32f;

    public int Within { get; private set; }

    public int Granted { get; private set; }

    public int Rock { get; private set; }

    public int Wall { get; private set; }

    public int Door { get; private set; }

    public int Step { get; private set; }

    /// <summary>Refused pairs with nothing of these between: a fault of the rule.</summary>
    public int Unexplained { get; private set; }

    public void Add(bool granted, (int X, int Y) from, (int X, int Y) thing, ChunkWorld2D world)
    {
        this.Within++;
        if (granted)
        {
            this.Granted++;
            return;
        }

        this.Blame(from, thing, world);
    }

    public override string ToString() =>
        $"within {this.Within}, granted {this.Granted}, refused {this.Within - this.Granted} " +
        $"(rock or void {this.Rock}, wall {this.Wall}, door {this.Door}, step {this.Step}, unexplained {this.Unexplained})";

    // Walks the line finely, and the tiles beside its last corner, apart from the rule under test.
    private void Blame((int X, int Y) from, (int X, int Y) thing, ChunkWorld2D world)
    {
        Vector2 start = new((from.X + 0.5f) * Size, (from.Y + 0.5f) * Size);
        Vector2 end = Vector2.Clamp(start, new Vector2(thing.X * Size, thing.Y * Size), new Vector2((thing.X + 1) * Size, (thing.Y + 1) * Size));
        bool rock = false;
        bool wall = false;
        bool door = false;
        bool step = false;
        (int X, int Y) before = from;
        const int Samples = 512;
        for (int i = 1; i <= Samples; i++)
        {
            Vector2 at = Vector2.Lerp(start, end, i / (float)Samples);
            Look(((int)MathF.Floor(at.X / Size), (int)MathF.Floor(at.Y / Size)));
        }

        Look((thing.X, thing.Y + Math.Sign(from.Y - thing.Y)));
        Look((thing.X + Math.Sign(from.X - thing.X), thing.Y));
        Look(thing);
        _ = rock ? this.Rock++ : wall ? this.Wall++ : door ? this.Door++ : step ? this.Step++ : this.Unexplained++;

        void Look((int X, int Y) tile)
        {
            step |= world.Ground.PeekTile(tile.X, tile.Y).HeightLevel != world.Ground.PeekTile(before.X, before.Y).HeightLevel;
            before = tile;
            if (tile == from || tile == thing)
            {
                return;
            }

            rock |= world.Ground.PeekTile(tile.X, tile.Y).IsRock;
            if (world.Buildings.TryGetStructure(tile.X, tile.Y, out StructureTile piece) && piece.ClosesRoom())
            {
                door |= piece.Category == StructureCategory.Door;
                wall |= piece.Category == StructureCategory.Wall;
            }
        }
    }
}
