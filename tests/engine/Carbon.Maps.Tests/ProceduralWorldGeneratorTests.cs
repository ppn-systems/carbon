// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class ProceduralWorldGeneratorTests
{
    [Fact]
    public void GenerateChunk_DeterministicSeed_ProducesIdenticalChunks()
    {
        ulong seed = 0x1234567890ABCDEFUL;
        ProceduralWorldGenerator gen1 = new(seed);
        ProceduralWorldGenerator gen2 = new(seed);

        Chunk2D chunk1 = gen1.GenerateChunk(0, 0);
        Chunk2D chunk2 = gen2.GenerateChunk(0, 0);

        for (int y = 0; y < Chunk2D.Size; y++)
        {
            for (int x = 0; x < Chunk2D.Size; x++)
            {
                ref readonly MapTile t1 = ref chunk1.GetTile(x, y);
                ref readonly MapTile t2 = ref chunk2.GetTile(x, y);

                Assert.Equal(t1.Biome, t2.Biome);
                Assert.Equal(t1.Elevation, t2.Elevation);
                Assert.Equal(t1.IsSolid, t2.IsSolid);
                Assert.Equal(t1.ColorRgba, t2.ColorRgba);
            }
        }
    }

    [Fact]
    public void GenerateChunk_DifferentSeed_ProducesDifferentChunks()
    {
        ProceduralWorldGenerator gen1 = new(1111UL);
        ProceduralWorldGenerator gen2 = new(9999UL);

        Chunk2D chunk1 = gen1.GenerateChunk(0, 0);
        Chunk2D chunk2 = gen2.GenerateChunk(0, 0);

        bool foundDifference = false;
        for (int i = 0; i < Chunk2D.Size && !foundDifference; i++)
        {
            if (chunk1.GetTile(i, i).Biome != chunk2.GetTile(i, i).Biome)
            {
                foundDifference = true;
            }
        }

        Assert.True(foundDifference);
    }

    [Fact]
    public void GenerateChunk_SeamlessAcrossBoundaries()
    {
        ulong seed = 777UL;
        ProceduralWorldGenerator generator = new(seed);

        Chunk2D chunkA = generator.GenerateChunk(chunkX: 0, chunkY: 0);
        Chunk2D chunkB = generator.GenerateChunk(chunkX: 1, chunkY: 0);

        // Right edge of chunk A is X=31, left edge of chunk B is X=0 (world X=32)
        ref readonly MapTile tileA = ref chunkA.GetTile(31, 15);
        ref readonly MapTile tileB = ref chunkB.GetTile(0, 15);

        MapTile sampleA = generator.SampleTile(31, 15);
        MapTile sampleB = generator.SampleTile(32, 15);

        Assert.Equal(sampleA.Biome, tileA.Biome);
        Assert.Equal(sampleB.Biome, tileB.Biome);
    }
}
