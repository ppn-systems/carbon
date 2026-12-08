// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class WhittakerBiomeResolverTests
{
    [Theory]
    [InlineData(0.10f, 0.5f, 0.5f, BiomeKind.DeepOcean)]
    [InlineData(0.28f, 0.5f, 0.5f, BiomeKind.ShallowWater)]
    [InlineData(0.35f, 0.5f, 0.5f, BiomeKind.BeachSand)]
    [InlineData(0.85f, 0.2f, 0.5f, BiomeKind.FrozenTundra)]
    [InlineData(0.85f, 0.85f, 0.5f, BiomeKind.VolcanicAshland)]
    [InlineData(0.50f, 0.15f, 0.5f, BiomeKind.FrozenTundra)]
    [InlineData(0.50f, 0.80f, 0.15f, BiomeKind.DuneDesert)]
    [InlineData(0.50f, 0.75f, 0.85f, BiomeKind.TropicalJungle)]
    [InlineData(0.50f, 0.50f, 0.85f, BiomeKind.MistySwamp)]
    [InlineData(0.50f, 0.50f, 0.60f, BiomeKind.AncientForest)]
    [InlineData(0.50f, 0.50f, 0.40f, BiomeKind.LushPlains)]
    [InlineData(0.90f, 0.10f, 0.50f, BiomeKind.AlpinePeaks)]
    [InlineData(0.50f, 0.65f, 0.35f, BiomeKind.Savanna)]
    [InlineData(0.50f, 0.50f, 0.68f, BiomeKind.BlossomWoods)]
    public void Resolve_CorrectlyMapsWhittakerBiomes(
        float elevation,
        float temperature,
        float moisture,
        BiomeKind expectedBiome)
    {
        BiomeKind actual = WhittakerBiomeResolver.Resolve(elevation, temperature, moisture);
        Assert.Equal(expectedBiome, actual);
    }

    [Fact]
    public void BiomeProperties_AllBiomesHaveDefinedProperties()
    {
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            ref readonly BiomeProperties props = ref BiomeProperties.Get(biome);
            Assert.Equal(biome, props.Type);

            if (biome is BiomeKind.DeepOcean or BiomeKind.SkyAbyss)
            {
                Assert.True(props.IsSolid);
                Assert.Equal(0f, props.MoveSpeedMultiplier);
            }
            else
            {
                Assert.False(props.IsSolid);
                Assert.True(props.MoveSpeedMultiplier > 0f);
            }
        }
    }
}
