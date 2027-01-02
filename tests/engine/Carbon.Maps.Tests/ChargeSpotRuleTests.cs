// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Charges;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Where a charge can be set down (ADR-229 D1, D2), asked alike by a server and by its client.</summary>
public sealed class ChargeSpotRuleTests
{
    private const float Reach = 2f;

    [Fact]
    public void AServerAndItsClient_GiveTheSameAnswer_OverAStretchOfAMine()
    {
        // A server and its client each build the world from the one seed; both load the nine chunks around the spawn.
        ChunkWorld2D server = new(new CavernWorldGenerator(42UL));
        ChunkWorld2D client = new(new CavernWorldGenerator(42UL));
        (int spawnX, int spawnY) = server.SpawnTile;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                int cx = Chunk2D.ToChunkCoord(spawnX) + dx;
                int cy = Chunk2D.ToChunkCoord(spawnY) + dy;
                _ = server.Chunks.GetOrCreate(cx, cy);
                _ = client.Chunks.GetOrCreate(cx, cy);
            }
        }

        Dictionary<ChargeSpot, int> seen = [];
        for (int heroX = spawnX - 24; heroX <= spawnX + 24; heroX += 3)
        {
            for (int heroY = spawnY - 24; heroY <= spawnY + 24; heroY += 3)
            {
                // A hero stands on the floor of the mine, never in its rock.
                if (!server.NavGrid.IsWalkable(heroX, heroY))
                {
                    continue;
                }

                Vector2 hero = TileSpace.Middle(heroX, heroY, server.TileSize);
                for (int dx = -3; dx <= 3; dx++)
                {
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        ChargeSpot told = ChargeSpotRule.Judge(server, hero, heroX + dx, heroY + dy, Reach);
                        ChargeSpotRule.Judge(client, hero, heroX + dx, heroY + dy, Reach)
                            .Should().Be(told, $"tile ({heroX + dx}, {heroY + dy}) from ({heroX}, {heroY})");
                        seen[told] = seen.GetValueOrDefault(told) + 1;
                    }
                }
            }
        }

        seen.Keys.Should().Contain([ChargeSpot.Free, ChargeSpot.TooFar, ChargeSpot.Taken, ChargeSpot.Hidden], "the stretch holds every case");
    }

    [Theory]
    [InlineData(2, 0, ChargeSpot.Free)]
    [InlineData(3, 0, ChargeSpot.TooFar)]
    [InlineData(2, 1, ChargeSpot.TooFar)]
    [InlineData(1, 1, ChargeSpot.Free)]
    public void TheReach_GoesFromTheHeroToTheCentreOfTheTile(int x, int y, ChargeSpot expected)
    {
        ChunkWorld2D world = OpenGround();
        Vector2 hero = TileSpace.Middle(0, 0, world.TileSize);

        ChargeSpotRule.Judge(world, hero, x, y, Reach).Should().Be(expected);
    }

    [Fact]
    public void ACornerOfTwoClosedTiles_HidesTheTileBeyondIt()
    {
        ChunkWorld2D world = OpenGround();
        MapTile rock = new(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, true, 0);
        world.LayTile(1, 0, rock);
        world.LayTile(0, 1, rock);

        ChargeSpotRule.Judge(world, TileSpace.Middle(0, 0, world.TileSize), 1, 1, Reach).Should().Be(ChargeSpot.Hidden);
    }

    private static ChunkWorld2D OpenGround()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(11UL));
        for (int y = -3; y <= 3; y++)
        {
            for (int x = -3; x <= 4; x++)
            {
                world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Props.RemoveAll(static _ => true);
            }
        }

        return world;
    }
}
