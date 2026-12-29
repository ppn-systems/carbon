// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A guest reaches the innkeeper over the counter (ADR-212 D4).</summary>
public sealed class InnCounterReachTests
{
    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)1)]
    [InlineData((byte)2)]
    [InlineData((byte)3)]
    public void Keeper_IsReachedFromEveryTileBeforeTheCounter(byte variant)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(1337UL);
        InnSites sites = (InnSites)generator.Places[0];
        PlaceSite inn = First(sites, variant);
        ChunkWorld2D world = new(generator);
        new GeneratedSiteStreamer(world)
            .EnsureAround(Chunk2D.ToChunkCoord(inn.TileX), Chunk2D.ToChunkCoord(inn.TileY), 1)
            .Should().BeGreaterThan(0);
        float tile = world.TileSize;
        (int keeperX, int keeperY) = sites.KeeperTile(in inn);
        Vector2 keeper = new((keeperX + 0.5f) * tile, (keeperY + 0.5f) * tile);
        List<(int X, int Y)> counter = [];
        foreach (VillageFurniture piece in InnLayouts.Of(variant).Furniture)
        {
            if (piece.Type == StructureKind.InnCounter)
            {
                for (int x = 0; x < 3; x++)
                {
                    counter.Add((inn.TileX - InnLayouts.DoorX + piece.X + x, inn.TileY - InnLayouts.DoorstepY + piece.Y));
                }
            }
        }

        counter.Should().HaveCount(3);
        foreach ((int x, int y) in counter)
        {
            world.Buildings.TryGetStructure(x, y, out _).Should().BeTrue("the counter stands between");
            Vector2 guest = new((x + 0.5f) * tile, (y + 1.5f) * tile);
            world.Hand.ReachesPoint(guest, keeper, InteractionReach.TalkPx)
                .Should().BeTrue($"a guest at {x},{y + 1} speaks with the keeper of variant {variant}");
        }
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)1)]
    [InlineData((byte)2)]
    [InlineData((byte)3)]
    public void Keeper_IsNotReachedFromOutsideTheHouse(byte variant)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(1337UL);
        InnSites sites = (InnSites)generator.Places[0];
        PlaceSite inn = First(sites, variant);
        ChunkWorld2D world = new(generator);
        _ = new GeneratedSiteStreamer(world).EnsureAround(Chunk2D.ToChunkCoord(inn.TileX), Chunk2D.ToChunkCoord(inn.TileY), 1);
        float tile = world.TileSize;
        (int keeperX, int keeperY) = sites.KeeperTile(in inn);
        Vector2 keeper = new((keeperX + 0.5f) * tile, (keeperY + 0.5f) * tile);
        (int left, int top) = (inn.TileX - InnLayouts.DoorX, inn.TileY - InnLayouts.DoorstepY);
        int span = (int)(InteractionReach.TalkPx / tile) + 1;
        List<(int X, int Y)> reached = [];
        for (int y = keeperY - span; y <= keeperY + span; y++)
        {
            for (int x = keeperX - span; x <= keeperX + span; x++)
            {
                bool outside = x < left || x >= left + InnLayouts.Width || y < top || y >= inn.TileY - 1;
                Vector2 stranger = new((x + 0.5f) * tile, (y + 0.5f) * tile);
                if (outside && world.Hand.ReachesPoint(stranger, keeper, InteractionReach.TalkPx))
                {
                    reached.Add((x - left, y - top));
                }
            }
        }

        reached.Should().BeEmpty();
    }

    [Fact]
    public void Inn_BuiltAgainOverItsOwnPieces_IsToldOfOnceMore()
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(1337UL);
        PlaceSite inn = First((InnSites)generator.Places[0], 0);
        ChunkWorld2D world = new(generator);
        (int cx, int cy) = (Chunk2D.ToChunkCoord(inn.TileX), Chunk2D.ToChunkCoord(inn.TileY));
        int told = 0;
        GeneratedSiteStreamer first = new(world, onPlaceRaised: (_, site) => told += site == inn ? 1 : 0);
        _ = first.EnsureAround(cx, cy, 1);
        _ = first.EnsureAround(cx, cy, 1);
        told.Should().Be(1, "a running world builds a place once");

        // A restarted world starts with a new streamer over the pieces it kept, and staffs the house again.
        _ = new GeneratedSiteStreamer(world, onPlaceRaised: (_, site) => told += site == inn ? 1 : 0).EnsureAround(cx, cy, 1);

        told.Should().Be(2);
    }

    private static PlaceSite First(InnSites sites, byte variant)
    {
        for (int cellY = -3; cellY < 3; cellY++)
        {
            for (int cellX = -3; cellX < 3; cellX++)
            {
                PlaceSite site = sites.GetCell(cellX, cellY);
                if (site.Exists && site.Variant == variant)
                {
                    return site;
                }
            }
        }

        return default;
    }
}
