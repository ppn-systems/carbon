// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The search behind a quest mark (ADR-122 D3).</summary>
public sealed class BiomeAreaSearchTests
{
    private const ulong Seed = 1337UL;

    [Theory]
    [InlineData(BiomeKind.LushPlains)]
    [InlineData(BiomeKind.AncientForest)]
    [InlineData(BiomeKind.Savanna)]
    public void TryFindNearest_ReturnsTheNearestLatticeTileOfTheBiome(BiomeKind biome)
    {
        ProceduralWorldGenerator generator = new(Seed);
        (int sx, int sy) = generator.SpawnTile;

        Assert.True(BiomeAreaSearch.TryFindNearest(generator, BiomeAreaSearch.Bit(biome), sx, sy, static () => false, out int x, out int y));

        Assert.Equal(biome, generator.SampleTile(x, y).Biome);
        Assert.Equal(0, (x - sx) % BiomeAreaSearch.Step);
        Assert.Equal(0, (y - sy) % BiomeAreaSearch.Step);
        long best = Square(x - sx) + Square(y - sy);
        Assert.InRange(best, 0L, Square(BiomeAreaSearch.MaxRadius));
        int rings = (int)(System.Math.Sqrt(best) / BiomeAreaSearch.Step) + 1;
        for (int ky = -rings; ky <= rings; ky++)
        {
            for (int kx = -rings; kx <= rings; kx++)
            {
                int dx = kx * BiomeAreaSearch.Step;
                int dy = ky * BiomeAreaSearch.Step;
                // The climate scan skips rivers, so only a tile it can see may beat the result.
                if (Square(dx) + Square(dy) < best && generator.SampleClimateBiome(sx + dx, sy + dy) == biome)
                {
                    Assert.NotEqual(biome, generator.SampleTile(sx + dx, sy + dy).Biome);
                }
            }
        }
    }

    [Fact]
    public void TryFindNearest_WalksSixteenTileRingsOutToTwoThousandTiles()
    {
        int rings = 0;

        bool found = BiomeAreaSearch.TryFindNearest(new ProceduralWorldGenerator(Seed), 0U, 0, 0, () => ++rings < 0, out _, out _);

        Assert.False(found);
        Assert.Equal(16, BiomeAreaSearch.Step);
        Assert.Equal(2000, BiomeAreaSearch.MaxRadius);
        Assert.Equal((2000 / 16) + 1, rings);
    }

    [Fact]
    public void TryFindNearest_WhenStopped_GivesNothing()
    {
        int asked = 0;

        bool found = BiomeAreaSearch.TryFindNearest(
            new ProceduralWorldGenerator(Seed), uint.MaxValue, 0, 0, () => ++asked > 0, out _, out _);

        Assert.False(found);
        Assert.Equal(1, asked);
    }

    private static long Square(int value) => (long)value * value;
}
