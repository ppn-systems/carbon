// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Build;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The build palette is told by its caller whether building costs nothing (prompt 326, D8).</summary>
public sealed class BuildFreeOfCostTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Refresh_WithAnEmptyBag_CoversTheMaterialsOnlyWhenFree(bool freeBuild)
    {
        IWorldConstructionView construction = Substitute.For<IWorldConstructionView>();
        construction.StructureDefinitions.Returns(StructureCatalog.LoadEmbedded());
        BuildSnapshot snapshot = new();
        RectangleF panel = BuildPaletteWidget.ComputePanelBounds(1280, 720);

        snapshot.Refresh(construction, new StillWorld(), new BuildPaletteState { IsOpen = true }, in panel, mouse: null, freeBuild);

        snapshot.Pieces.Shown[0].Cost.Should().NotBeEmpty("a piece that costs nothing would prove nothing");
        snapshot.HasMaterials(0).Should().Be(freeBuild);
        snapshot.FreeBuild.Should().Be(freeBuild);
    }
}
