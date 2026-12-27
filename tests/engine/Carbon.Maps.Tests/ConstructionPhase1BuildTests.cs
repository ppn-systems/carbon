// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class ConstructionPhase1BuildTests
{
    [Fact]
    public void StructureCatalog_ParsesInteractionOffsetAndSupportOverlayRadius()
    {
        StructureCatalog catalog = ConstructionFixtures.Catalog;

        catalog.TryGet(StructureKind.Workbench, out StructureDefinition workbench).Should().BeTrue();
        workbench.HasInteractionCell.Should().BeTrue();
        workbench.GetRotatedInteractionCell(10, 20, StructureRotation.North).Should().Be((10, 21));
        workbench.GetRotatedInteractionCell(10, 20, StructureRotation.East).Should().Be((9, 20));
        workbench.GetRotatedInteractionCell(10, 20, StructureRotation.South).Should().Be((11, 19));
        workbench.GetRotatedInteractionCell(10, 20, StructureRotation.West).Should().Be((11, 21));

        catalog.TryGet(StructureKind.RoofPillar, out StructureDefinition pillar).Should().BeTrue();
        pillar.SupportOverlayRadius.Should().Be(6);
    }
}
