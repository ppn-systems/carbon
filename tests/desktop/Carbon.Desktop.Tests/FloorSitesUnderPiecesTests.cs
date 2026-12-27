// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-192 on the client: which sites are floors under pieces, and what a refusal says.</summary>
public sealed class FloorSitesUnderPiecesTests
{
    [Fact]
    public void IsFloor_EveryKindOfTheCatalog_IsAFloorThatIsNoBridge()
    {
        StructureCatalog catalog = TestStructures.Shipped;

        foreach (StructureKind kind in Enum.GetValues<StructureKind>().Where(k => catalog.TryGet(k, out _)))
        {
            _ = catalog.TryGet(kind, out StructureDefinition definition);
            FloorSitesUnderPieces.IsFloor(kind).Should().Be(
                definition.Category == StructureCategory.Floor && !definition.IsBridge, $"{kind}");
        }
    }

    [Fact]
    public void DescribeFor_SoftGround_SendsSoilPiecesToSoilAndOthersToAFloor()
    {
        string other = BuildOutcomeText.DescribeFor(BuildOutcomeCode.InsufficientAffordance, StructureKind.RoofPillar);

        other.Should().Be(GameText.Get("build.result.insufficient_affordance"));
        BuildOutcomeText.DescribeFor(BuildOutcomeCode.InsufficientAffordance, StructureKind.FarmPlot)
            .Should().Be(GameText.Get("build.result.not_farmland")).And.NotBe(other);
    }
}
