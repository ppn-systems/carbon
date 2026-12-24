// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the build palette says a structure does (ADR-125).</summary>
public sealed class StructureHintTests
{
    [Theory]
    [InlineData(StructureKind.Sprinkler)]
    [InlineData(StructureKind.SteelSprinkler)]
    [InlineData(StructureKind.StandingTorch)]
    [InlineData(StructureKind.WallTorch)]
    public void SprinklersAndTorches_HaveAHint(StructureKind type) =>
        GameText.StructureHint(type).Should().NotBeEmpty();

    [Fact]
    public void AStructureWithoutAHint_ShowsNone() =>
        GameText.StructureHint(StructureKind.WoodWall).Should().BeEmpty();
}
