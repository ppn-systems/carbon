// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class WorldGeneratorKindTests
{
    [Theory]
    [InlineData(WorldGeneratorKinds.Skyhaven)]
    [InlineData(WorldGeneratorKinds.Cavern)]
    [InlineData(WorldGeneratorKinds.Tower)]
    [InlineData(WorldGeneratorKinds.Rift)]
    [InlineData(WorldGeneratorKinds.Warfield)]
    [InlineData("WarField")]
    [InlineData(WorldGeneratorKinds.Procedural)]
    [InlineData("Procedural")]
    public void IsProcedural_SaysWhatCreateBuilds(string? kind)
    {
        IWorldGenerator generator = WorldGeneratorFactory.Create(kind!, 7UL, 0.01f, 32f, StructureCatalog.LoadEmbedded());

        WorldGeneratorFactory.IsProcedural(kind!).Should().Be(generator is ProceduralWorldGenerator);
        WorldGeneratorFactory.IsKnown(kind!).Should().BeTrue();
    }

    [Theory]
    [InlineData("overworld")]
    [InlineData("")]
    [InlineData(null)]
    public void Create_AKindThereIsNoGeneratorOf_Throws(string? kind)
    {
        Action create = () => WorldGeneratorFactory.Create(kind!, 7UL, 0.01f, 32f, StructureCatalog.LoadEmbedded());

        create.Should().Throw<ArgumentException>();
        WorldGeneratorFactory.IsKnown(kind!).Should().BeFalse();
    }
}
