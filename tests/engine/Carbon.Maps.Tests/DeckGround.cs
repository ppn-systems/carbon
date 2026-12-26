// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;

namespace Carbon.Maps.Tests;

/// <summary>
/// A river of shallow water (columns <see cref="West"/> to <see cref="East"/>) between two high banks, walled in, with a
/// bridge along row <see cref="Deck"/>.
/// </summary>
internal static class DeckGround
{
    public const int West = 5;
    public const int East = 8;
    public const int Deck = 8;

    public static ChunkWorld2D Build(byte bankHeight, bool bridged = true)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        _ = world.Chunks.GetOrCreate(0, 0).Props.RemoveAll(static _ => true);
        for (int y = 0; y <= 16; y++)
        {
            for (int x = 0; x <= 16; x++)
            {
                bool border = x is 0 or 16 || y is 0 or 16;
                bool water = x is >= West and <= East;
                world.LayTile(x, y, new MapTile(
                    water ? BiomeKind.ShallowWater : BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, border, 0, water ? (byte)0 : bankHeight));
            }
        }

        for (int x = West; bridged && x <= East; x++)
        {
            world.Buildings.ForcePlaceStructure(x, Deck, StructureKind.WoodBridge);
        }

        return world;
    }

    public static Vector2 Centre(int x, int y) => new((x + 0.5f) * 32f, (y + 0.5f) * 32f);
}
