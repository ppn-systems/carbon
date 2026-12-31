// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Hud.Status.Villages;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Building.Structures;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Which sign the hero stands by (ADR-152 D5); the hero of <see cref="StillWorld"/> stands on tile 12, 12.</summary>
public sealed class NearbyVillageSignTests
{
    [Fact]
    public void TryFind_ASignWithinThreeTiles_IsTheNearestOne()
    {
        StillWorld world = new();
        Put(world, 12, 9);
        Put(world, 13, 11);

        Assert.True(NearbyVillageSign.TryFind(world, out int x, out int y));
        Assert.Equal((13, 11), (x, y));
    }

    [Fact]
    public void TryFind_ASignFartherThanThreeTiles_IsNotRead()
    {
        StillWorld world = new();
        Put(world, 12, 7);
        Put(world, 17, 12);

        Assert.False(NearbyVillageSign.TryFind(world, out _, out _));
    }

    private static void Put(StillWorld world, int x, int y)
    {
        StructureTile sign = StructureTile.Empty with { Type = StructureKind.VillageSign, Category = StructureCategory.Furniture };
        world.ChunkWorld.Buildings.PlaceStructure(x, y, in sign);
    }
}
