// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class StructureLightTests
{
    [Theory]
    [InlineData(StructureKind.Campfire, 10)]
    [InlineData(StructureKind.StandingTorch, 8)]
    [InlineData(StructureKind.WallTorch, 8)]
    [InlineData(StructureKind.StarLantern, 10)]
    [InlineData(StructureKind.JackOLantern, 10)]
    [InlineData(StructureKind.Fireplace, 8)]
    [InlineData(StructureKind.Chandelier, 8)]
    public void IsInLight_LightGivingStructure_ReachesItsRadiusUntilDemolished(StructureKind kind, int radius)
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        grid.ForcePlaceStructure(15, -1, kind);

        grid.Lights.IsInLight(15 + radius, -1).Should().BeTrue();
        grid.Lights.IsInLight(15, -1 - radius).Should().BeTrue();
        grid.Lights.IsInLight(15 + radius + 1, -1).Should().BeFalse();

        grid.TryDemolishStructure(15, -1).Should().BeTrue();
        grid.Lights.IsInLight(15, -1).Should().BeFalse();
    }

    [Fact]
    public void IsInLight_HostsOwnCatalog_DecidesTheRadius()
    {
        using System.IO.Stream stream = typeof(StructureCatalog).Assembly.GetManifestResourceStream(StructureCatalog.EmbeddedResourceName)!;
        using System.IO.StreamReader reader = new(stream);
        string edited = reader.ReadToEnd().Replace("\"lightRadius\": 8", "\"lightRadius\": 20", System.StringComparison.Ordinal);
        BuildingGrid grid = new(StructureCatalog.Parse(edited), PieceListeners.None);

        grid.ForcePlaceStructure(0, 0, StructureKind.StandingTorch);

        grid.Lights.IsInLight(20, 0).Should().BeTrue();
    }

    [Fact]
    public void IsInLight_Furnace_ShinesOnlyWhileItBurns()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        grid.ForcePlaceStructure(3, 3, StructureKind.Furnace);
        grid.Lights.IsInLight(5, 3).Should().BeFalse("a cold furnace gives no light");

        grid.SetFurnaceLit(3, 3, lit: true, out _).Should().BeTrue();
        grid.Lights.IsInLight(11, 3).Should().BeTrue();
        grid.Lights.IsInLight(12, 3).Should().BeFalse();

        grid.SetFurnaceLit(3, 3, lit: false, out _).Should().BeTrue();
        grid.Lights.IsInLight(5, 3).Should().BeFalse();
    }

    [Fact]
    public void IsInLight_DestroyedTorch_GoesDarkAndItsNeighbourStillShines()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        grid.ForcePlaceStructure(0, 0, StructureKind.StandingTorch);
        grid.ForcePlaceStructure(1, 0, StructureKind.StandingTorch);

        grid.ApplyDamage(0, 0, 10_000f, out StructureTile torch).Should().BeTrue();

        torch.IsDestroyed.Should().BeTrue();
        grid.Lights.IsInLight(-8, 0).Should().BeFalse("only the destroyed torch reached that far");
        grid.Lights.IsInLight(9, 0).Should().BeTrue();
    }

    [Fact]
    public void IsInLight_UnlitStructure_GivesNone()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        grid.ForcePlaceStructure(0, 0, StructureKind.Workbench);

        grid.Lights.IsInLight(0, 0).Should().BeFalse();
    }
}
