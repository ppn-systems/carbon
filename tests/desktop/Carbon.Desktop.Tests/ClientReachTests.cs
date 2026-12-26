// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Networking.World;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The client predicts reach exactly as the server checks it: a forge anvil counts within
/// <c>StationReach.StructureTiles</c> (5) tiles.
/// </summary>
public sealed class ClientReachTests
{
    private const float TileSize = 32f;

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void IsAnvilInReach_AnvilTilesAway_CountsWithinTheServersFiveTiles(int tilesAway, bool expected)
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        grid.ForcePlaceStructure(tilesAway, 0, StructureKind.ForgeAnvil);

        StationSession.IsAnvilInReach(grid, new Vector2(0.5f * TileSize, 0.5f * TileSize), TileSize).Should().Be(expected);
    }

    [Fact]
    public void IsAnvilInReach_Workbench_DoesNotCount()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        grid.ForcePlaceStructure(1, 0, StructureKind.Workbench);

        StationSession.IsAnvilInReach(grid, new Vector2(0.5f * TileSize, 0.5f * TileSize), TileSize).Should().BeFalse();
    }
}
