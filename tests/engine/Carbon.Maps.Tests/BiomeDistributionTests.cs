// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Generators.Stages;
using Xunit;
using Carbon.Maps.Hydrology.Rivers;

namespace Carbon.Maps.Tests;

/// <summary>
/// Macro biome balance of the overworld climate (terrain, climate and biome stages; rivers left out so the survey stays
/// fast): every land biome gets a playable share and no climate band swallows the map. The same numbers, with rivers,
/// come from <c>tools/worldgen-preview</c>.
/// </summary>
public sealed class BiomeDistributionTests
{
    private const int HalfTiles = 6144;
    private const int Stride = 48;

    [Theory]
    [InlineData(1337UL)]
    [InlineData(2UL)]
    [InlineData(42UL)]
    public void Survey_LandBiomes_EachHaveAPlayableShareAndNoneDominates(ulong seed)
    {
        float[] shares = Survey(seed);
        float water = shares[(int)BiomeKind.DeepOcean] + shares[(int)BiomeKind.ShallowWater];
        string table = Describe(shares);
        Assert.True(water is >= 0.15f and <= 0.40f, $"water covers {water:P1}: {table}");
        Assert.True(shares[(int)BiomeKind.FrozenTundra] + shares[(int)BiomeKind.AlpinePeaks] <= 0.24f, $"the cold lands must not swallow the map: {table}");
        Assert.True(shares[(int)BiomeKind.DuneDesert] >= 0.015f, $"deserts must be common enough to find: {table}");
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            if (biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.SkyAbyss || BiomeLand.IsUnderground(biome))
            {
                continue;
            }

            Assert.True(shares[(int)biome] <= 0.22f, $"{biome} covers {shares[(int)biome]:P1} of the survey: {table}");
            Assert.True(shares[(int)biome] >= 0.005f, $"{biome} covers only {shares[(int)biome]:P1} of the survey: {table}");
        }
    }

    internal static float[] Survey(ulong seed)
    {
        ElevationStage elevation = new(seed);
        ITileStage[] stages = [elevation, new ClimateStage(seed), new HydrologyStage(seed, new NoRivers()), new BiomeStage(seed)];
        int[] counts = new int[Enum.GetValues<BiomeKind>().Length];
        int total = 0;
        for (int y = -HalfTiles; y < HalfTiles; y += Stride)
        {
            for (int x = -HalfTiles; x < HalfTiles; x += Stride)
            {
                TileSample sample = default;
                sample.WorldX = x;
                sample.WorldY = y;
                sample.Fx = x * ProceduralWorldGenerator.DefaultFrequency;
                sample.Fy = y * ProceduralWorldGenerator.DefaultFrequency;
                foreach (ITileStage stage in stages)
                {
                    if (!stage.Apply(ref sample))
                    {
                        break;
                    }
                }

                counts[(int)sample.Tile.Biome]++;
                total++;
            }
        }

        float[] shares = new float[counts.Length];
        for (int i = 0; i < counts.Length; i++)
        {
            shares[i] = counts[i] / (float)total;
        }

        return shares;
    }

    internal static string Describe(float[] shares)
    {
        string text = string.Empty;
        for (int i = 0; i < shares.Length; i++)
        {
            text += $"{(BiomeKind)i} {shares[i]:P1}; ";
        }

        return text;
    }

    private sealed class NoRivers : IRiverDistanceSource
    {
        public float GetDistance(int worldX, int worldY) => float.MaxValue;

        public float GetDistance(int worldX, int worldY, out float waterDepth)
        {
            waterDepth = 0f;
            return float.MaxValue;
        }

        public float GetCoastDistance(int worldX, int worldY) => float.MaxValue;
    }
}
