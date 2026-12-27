// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Deterministic single/double chest pairing rules across runs, grids, owners, and damage states.</summary>
public sealed class ChestPairingTests
{
    private static readonly StructureCatalog s_catalog = StructureCatalog.LoadEmbedded();

    [Fact]
    public void Resolve_SingleAndHorizontalPair_ReturnsSymmetricHalves()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        PlaceChest(grid, 10, 10);

        ChestPair single = ChestPairing.Resolve(grid, 10, 10);
        single.IsDouble.Should().BeFalse();
        single.Capacity.Should().Be(27);
        single.RequestedHalf.Should().Be(ChestHalfKind.Standalone);

        PlaceChest(grid, 11, 10);
        ChestPair left = ChestPairing.Resolve(grid, 10, 10);
        ChestPair right = ChestPairing.Resolve(grid, 11, 10);

        left.Should().Be(new ChestPair(10, 10, 11, 10, true, ChestHalfKind.HorizontalLeft));
        right.Should().Be(new ChestPair(10, 10, 11, 10, true, ChestHalfKind.HorizontalRight));
        left.Capacity.Should().Be(54);
    }

    [Fact]
    public void Resolve_VerticalPairAndRunSplitting_NeverChainsThreeChests()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        PlaceChest(grid, 5, 5);
        PlaceChest(grid, 5, 6);

        ChestPairing.Resolve(grid, 5, 5).Should().Be(new ChestPair(5, 5, 5, 6, true, ChestHalfKind.VerticalTop));
        ChestPairing.Resolve(grid, 5, 6).Should().Be(new ChestPair(5, 5, 5, 6, true, ChestHalfKind.VerticalBottom));

        // 3 in a row (x = -2, -1, 0): (-2, -1) pair, 0 remains single.
        PlaceChest(grid, -2, 20);
        PlaceChest(grid, -1, 20);
        PlaceChest(grid, 0, 20);

        ChestPairing.Resolve(grid, -2, 20).RequestedHalf.Should().Be(ChestHalfKind.HorizontalLeft);
        ChestPairing.Resolve(grid, -1, 20).RequestedHalf.Should().Be(ChestHalfKind.HorizontalRight);
        ChestPairing.Resolve(grid, 0, 20).IsDouble.Should().BeFalse();

        // Adding x = 1 turns (-2..1) into two clean pairs: (-2,-1) and (0,1).
        PlaceChest(grid, 1, 20);
        ChestPairing.Resolve(grid, 0, 20).Should().Be(new ChestPair(0, 20, 1, 20, true, ChestHalfKind.HorizontalLeft));
        ChestPairing.Resolve(grid, 1, 20).Should().Be(new ChestPair(0, 20, 1, 20, true, ChestHalfKind.HorizontalRight));
    }

    [Fact]
    public void Resolve_LShapeAndTwoByTwoGrid_StayConsistentAndSymmetric()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        // 2x2 grid forms 2 horizontal double chests (horizontal precedence).
        PlaceChest(grid, 30, 30);
        PlaceChest(grid, 31, 30);
        PlaceChest(grid, 30, 31);
        PlaceChest(grid, 31, 31);

        ChestPairing.Resolve(grid, 30, 30).Should().Be(new ChestPair(30, 30, 31, 30, true, ChestHalfKind.HorizontalLeft));
        ChestPairing.Resolve(grid, 31, 30).Should().Be(new ChestPair(30, 30, 31, 30, true, ChestHalfKind.HorizontalRight));
        ChestPairing.Resolve(grid, 30, 31).Should().Be(new ChestPair(30, 31, 31, 31, true, ChestHalfKind.HorizontalLeft));
        ChestPairing.Resolve(grid, 31, 31).Should().Be(new ChestPair(30, 31, 31, 31, true, ChestHalfKind.HorizontalRight));

        // Removing (31, 31) leaves an L-shape: (30,30)-(31,30) paired, (30,31) single because (30,30) is already horizontal.
        grid.TryDemolishStructure(31, 31).Should().BeTrue();
        ChestPairing.Resolve(grid, 30, 31).IsDouble.Should().BeFalse();
    }

    [Fact]
    public void Resolve_DifferentOwnersOrDestroyedHalf_PreventsPairing()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        PlaceChest(grid, 40, 40);
        PlaceChest(grid, 41, 40);

        static ulong OwnerLookup(int x, int _) => x == 40 ? 100UL : 200UL;
        ChestPairing.Resolve(grid, 40, 40, OwnerLookup).IsDouble.Should().BeFalse();
        ChestPairing.Resolve(grid, 41, 40, OwnerLookup).IsDouble.Should().BeFalse();

        // Matching owners pair, and damaging one half into rubble unpairs the survivor.
        static ulong SameOwner(int x, int y) => 100UL;
        ChestPairing.Resolve(grid, 40, 40, SameOwner).IsDouble.Should().BeTrue();

        grid.TryGetStructure(41, 40, out StructureTile right).Should().BeTrue();
        grid.ApplyDamage(41, 40, right.MaxDurability, out _).Should().BeTrue();
        ChestPairing.Resolve(grid, 40, 40, SameOwner).IsDouble.Should().BeFalse();
    }

    private static void PlaceChest(BuildingGrid grid, int x, int y)
    {
        s_catalog.TryGet(StructureKind.WoodChest, out StructureDefinition def).Should().BeTrue();
        StructureTile chest = def.CreateTile();
        grid.PlaceStructure(x, y, in chest);
    }
}
