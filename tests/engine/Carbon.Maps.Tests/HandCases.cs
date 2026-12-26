// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Tests;

/// <summary>The cases of ADR-174: a world, where the hand is and what it wants.</summary>
internal static class HandCases
{
    public static (ChunkWorld2D World, Vector2 From, int X, int Y) Build(string name)
    {
        ChunkWorld2D world = HandGround.Plain();
        static Vector2 From(int x, int y) => HandGround.Centre(x, y);
        switch (name)
        {
            case "open":
                return (world, From(2, 8), 5, 8);
            case "wall":
                world.With(StructureKind.StoneWall, (4, 7), (4, 8), (4, 9));
                return (world, From(2, 8), 5, 8);
            case "corner of two walls":
                world.With(StructureKind.StoneWall, (6, 5), (5, 6));
                return (world, From(5, 5), 6, 6);
            case "corner of one wall":
                world.With(StructureKind.StoneWall, (6, 5));
                return (world, From(5, 5), 6, 6);
            case "closed door":
                world.With(StructureKind.StoneWall, (4, 7), (4, 9)).With(StructureKind.WoodDoor, (4, 8));
                return (world, From(2, 8), 5, 8);
            case "open door":
                world.With(StructureKind.StoneWall, (4, 7), (4, 9)).OpenedDoor((4, 8));
                return (world, From(2, 8), 5, 8);
            case "two open doors, in the first":
                world.With(StructureKind.StoneWall, (4, 7), (4, 9), (5, 7), (5, 9)).OpenedDoor((4, 8), (5, 8));
                return (world, From(4, 8), 6, 8);
            case "behind rock":
                world.Lay(4, 8, height: 0, rock: true);
                return (world, From(2, 8), 5, 8);
            case "on a ledge":
                world.Ledge(4);
                return (world, From(2, 8), 5, 8);
            case "below a ledge":
                world.Ledge(4);
                return (world, From(5, 8), 2, 8);
            case "on the ledge, beside it":
                world.Ledge(4);
                return (world, From(5, 8), 5, 9);
            case "over a cut corner":
                // The cut tile (5, 5): low ground shows in its south-east half, where the hand stands.
                world.CutCorner();
                return (world, From(6, 6), 5, 5);
            case "from the cut half of a tile":
                world.CutCorner();
                return (world, new Vector2(5.8f, 5.8f) * HandGround.Tile, 6, 5);
            case "from the upper half of a cut tile":
                world.CutCorner();
                return (world, new Vector2(5.2f, 5.2f) * HandGround.Tile, 6, 5);
            case "across a deck":
                Deck(world);
                return (world, From(3, 8), 8, 8);
            case "beside a deck":
                Deck(world);
                return (world, From(5, 8), 4, 8);
            case "behind a table":
                world.With(StructureKind.WoodTable, (3, 8), (4, 8));
                return (world, From(2, 8), 5, 8);
            case "behind a trunk":
                world.Prop(MapPropKind.OakTree, 4, 8);
                return (world, From(2, 8), 5, 8);
            case "behind a boulder":
                world.Prop(MapPropKind.Boulder, 4, 8);
                return (world, From(2, 8), 5, 8);
            case "across water":
                world.Lay(4, 8, height: 0, rock: true, biome: BiomeKind.DeepOcean);
                return (world, From(2, 8), 5, 8);
            case "on a tile of rock":
                world.Lay(5, 8, height: 0, rock: true);
                return (world, From(4, 8), 5, 8);
            case "in a wall":
                world.With(StructureKind.StoneWall, (5, 8));
                return (world, From(4, 8), 5, 8);
            case "its own tile is a step up":
                world.Lay(5, 8, height: 1);
                return (world, From(4, 8), 5, 8);
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, "No such case.");
        }
    }

    // A deck over water from column 5 to 7, between banks of height 1 west and height 0 east.
    private static void Deck(ChunkWorld2D world)
    {
        for (int y = 0; y <= 16; y++)
        {
            for (int x = 0; x <= 4; x++)
            {
                world.Lay(x, y, height: 1);
            }

            for (int x = 5; x <= 7; x++)
            {
                world.Lay(x, y, height: 0, rock: true, biome: BiomeKind.ShallowWater);
            }
        }

        world.With(StructureKind.WoodBridge, (5, 8), (6, 8), (7, 8));
    }
}
