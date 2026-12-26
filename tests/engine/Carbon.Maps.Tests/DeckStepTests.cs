// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Testing;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A deck has no steps (ADR-049): whoever steps onto or off one compares no heights.</summary>
public sealed class DeckStepTests
{
    public static TheoryData<int, int, int, int> Boarding => new()
    {
        { 4, 8, 5, 8 }, // from the bank onto the deck, straight
        { 4, 7, 5, 8 }, // and diagonally
        { 8, 8, 9, 8 }, // from the deck up to the far bank
        { 8, 8, 9, 9 },
    };

    [Theory]
    [MemberData(nameof(Boarding))]
    public void CanTraverse_ToOrFromADeck_IgnoresTheStep(int fromX, int fromY, int toX, int toY)
    {
        ChunkWorld2D world = DeckGround.Build(bankHeight: 1);

        Assert.True(world.NavGrid.CanTraverse(fromX, fromY, toX, toY));
        Assert.True(world.NavGrid.CanTraverse(toX, toY, fromX, fromY));
    }

    [Theory]
    [MemberData(nameof(Boarding))]
    public void CanTraverse_WithoutTheDeck_KeepsTheStep(int fromX, int fromY, int toX, int toY)
    {
        ChunkWorld2D world = DeckGround.Build(bankHeight: 1, bridged: false);

        Assert.False(world.NavGrid.CanTraverse(fromX, fromY, toX, toY));
        Assert.False(world.NavGrid.CanTraverse(toX, toY, fromX, fromY));
    }

    [Fact]
    public void CanTraverse_OntoADestroyedDeck_KeepsTheStep()
    {
        ChunkWorld2D world = DeckGround.Build(bankHeight: 1);

        Assert.True(world.Buildings.ApplyDamage(DeckGround.West, DeckGround.Deck, 1_000_000f, out _));

        Assert.False(world.NavGrid.CanTraverse(4, DeckGround.Deck, DeckGround.West, DeckGround.Deck));
    }

    [Fact]
    public void CanTraverse_OntoAWallOnADeck_IsStillClosed()
    {
        ChunkWorld2D world = DeckGround.Build(bankHeight: 1);
        world.Buildings.ForcePlaceStructure(DeckGround.West, DeckGround.Deck, StructureKind.StoneWall);

        Assert.False(world.NavGrid.CanTraverse(4, DeckGround.Deck, DeckGround.West, DeckGround.Deck));
    }

    [Fact]
    public void CanTraverse_OfAWaterCreature_KeepsTheStepUnderADeck()
    {
        ChunkWorld2D world = DeckGround.Build(bankHeight: 1);
        world.LayTile(DeckGround.West, DeckGround.Deck, new MapTile(BiomeKind.ShallowWater, 0.3f, 0.5f, 0.5f, false, 0, 1));
        uint bound = TerrainMask.WaterBound(uint.MaxValue, 1, 5);

        Assert.False(world.NavGrid.CanTraverse(DeckGround.West, DeckGround.Deck, DeckGround.West, DeckGround.Deck + 1, bound));
    }

    [Theory]
    [InlineData(1, false)] // a walker's grid over one step
    [InlineData(2, true)] // a jumper's over two
    [InlineData(1, true)] // a land monster already came over a single step
    public void FindPath_AcrossTheDeck_ClimbsFromBankToBank(byte bankHeight, bool jumper)
    {
        ChunkWorld2D world = DeckGround.Build(bankHeight);
        ITileWalkabilityGrid grid = jumper ? world.NavGrid.ForTerrainMask(uint.MaxValue & ~TerrainMask.Grounded) : world.NavGrid;
        Span<(int X, int Y)> path = stackalloc (int X, int Y)[128];

        PathSearchStatus status = new GridPathfinder(maxNodes: 1024).FindPath(grid, (2, DeckGround.Deck), (12, DeckGround.Deck), path, out _);

        Assert.Equal(PathSearchStatus.Found, status);
    }

    [Fact]
    public void Raycast_AlongABridge_HitsNothing()
    {
        ChunkWorld2D world = DeckGround.Build(bankHeight: 1);
        Ray2D ray = new(DeckGround.Centre(2, DeckGround.Deck), Vector2.UnitX, maxDistance: 10 * 32f);

        Assert.False(world.Physics.RaycastWay(in ray, uint.MaxValue, out _));
    }

    [Fact]
    public void ResolveCircleCollision_SteppingSouthFromAHighBankOntoADeck_IsNotPushedBack()
    {
        ChunkWorld2D world = DeckGround.Build(bankHeight: 1, bridged: false);
        for (int x = 6; x <= 8; x++)
        {
            world.LayTile(x, 4, new MapTile(BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, false, 0, 1));
        }

        world.Buildings.ForcePlaceStructure(7, 5, StructureKind.WoodBridge);
        Vector2 position = new(7.5f * 32f, (5f * 32f) - 4f);
        Vector2 before = position;

        Assert.False(world.Physics.ResolveCircleCollision(ref position, 8f, uint.MaxValue, out _));
        Assert.Equal(before, position);
    }

    [Fact]
    public void ResolveCircleCollision_OnASpurBesideADeck_MeetsNoSlantedWall()
    {
        ChunkWorld2D world = DeckGround.Build(bankHeight: 1);
        MapTile low = new(BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, false, 0, 0);
        world.LayTile(3, DeckGround.Deck, low);
        world.LayTile(4, DeckGround.Deck + 1, low);
        Vector2 position = new((4f * 32f) + 8f, (DeckGround.Deck * 32f) + 8f);
        Vector2 before = position;

        Assert.False(world.Physics.ResolveCircleCollision(ref position, 6f, uint.MaxValue, out _));
        Assert.Equal(before, position);
    }
}
