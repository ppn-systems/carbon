// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Hydrology;
using Carbon.Physics.Obstacles;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>The trait that lets a species walk in lava (ADR-227 D8).</summary>
public sealed class LavaTraitTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TerrainMaskOf_ASpecies_EntersLavaOnlyWithTheTrait(bool walksInLava)
    {
        uint mask = MonsterFactory.TerrainMaskOf(new MonsterDefinition { Id = "kiln", WalksInLava = walksInLava });

        TerrainMask.EntersLava(mask).Should().Be(walksInLava);
        TerrainMask.CanSwim(mask).Should().BeFalse("the fire does not teach one to swim");
    }

    [Theory]
    [InlineData("kiln_hound")]
    [InlineData("magma_tortoise")]
    public void TerrainMaskOf_TheBeastsOfTheFire_AsShipped_EntersLava(string species)
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        catalog.TryGetIndex(species, out ushort index).Should().BeTrue();

        TerrainMask.EntersLava(MonsterFactory.TerrainMaskOf(catalog.GetDefinition(index))).Should().BeTrue();
    }

    [Fact]
    public void TerrainMaskOf_AWaterCreature_NeverEntersLava()
    {
        uint mask = MonsterFactory.TerrainMaskOf(
            new MonsterDefinition { Id = "eel", Habitat = new WaterHabitat(WaterDepthTier.Shore, WaterDepthTier.Deep) });

        TerrainMask.EntersLava(mask).Should().BeFalse();
    }
}
