// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class WorldGeneratorKindTests
{
    [Theory]
    [InlineData(WorldGeneratorFactory.SkyhavenKind)]
    [InlineData(WorldGeneratorFactory.CavernKind)]
    [InlineData(WorldGeneratorFactory.TowerKind)]
    [InlineData(WorldGeneratorFactory.RiftKind)]
    [InlineData(WorldGeneratorFactory.WarfieldKind)]
    [InlineData("WarField")]
    [InlineData("overworld")]
    [InlineData("")]
    [InlineData(null)]
    public void IsProcedural_SaysWhatCreateBuilds(string? kind)
    {
        IWorldGenerator generator = WorldGeneratorFactory.Create(kind!, 7UL, 0.01f, 32f, StructureCatalog.LoadEmbedded());

        WorldGeneratorFactory.IsProcedural(kind!).Should().Be(generator is ProceduralWorldGenerator);
    }
}
