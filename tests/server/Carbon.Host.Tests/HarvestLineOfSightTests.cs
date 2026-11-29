// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Audit SA-8: the harvest key reaches a prop up to 4 tiles away (<c>structures.json</c> placement reach), so it must not
/// reach one behind a wall.
/// </summary>
public sealed class HarvestLineOfSightTests
{
    [Fact]
    public async Task TryHarvestProp_AWallBetweenThePlayerAndTheProp_IsRefusedAndStrikesNothing()
    {
        (int x, int y) = FindBushWithClearEastLine();
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(RegrowthWorldFixture.Rules(), x, y, ItemSlot.Empty).ConfigureAwait(true);
        StandTilesEastOf(f.World, x, y, tiles: 3);
        f.World.Chunks.Buildings.ForcePlaceStructure(x + 2, y, StructureType.StoneWall);

        f.World.TryHarvestProp(RegrowthWorldFixture.Conn, x, y).Status.Should().Be(OpStatus.OutOfRange, "the wall blocks the strike");
        f.Probe(x, y).Destroyed.Should().BeFalse();

        // The refusal started no cooldown: with the wall gone, the next strike lands at once.
        f.World.Chunks.Buildings.TryDemolishStructure(x + 2, y).Should().BeTrue();
        f.World.TryHarvestProp(RegrowthWorldFixture.Conn, x, y).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task TryHarvestProp_TheSameReachInTheOpen_Strikes()
    {
        (int x, int y) = FindBushWithClearEastLine();
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(RegrowthWorldFixture.Rules(), x, y, ItemSlot.Empty).ConfigureAwait(true);
        StandTilesEastOf(f.World, x, y, tiles: 3);

        f.World.TryHarvestProp(RegrowthWorldFixture.Conn, x, y).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task TryHarvestProp_AWallBesideTheLineOfSight_DoesNotBlockIt()
    {
        // Only a wall on the line counts: one a tile to the side of it does not.
        (int x, int y) = FindBushWithClearEastLine();
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(RegrowthWorldFixture.Rules(), x, y, ItemSlot.Empty).ConfigureAwait(true);
        StandTilesEastOf(f.World, x, y, tiles: 3);
        f.World.Chunks.Buildings.ForcePlaceStructure(x + 2, y + 1, StructureType.StoneWall);

        f.World.TryHarvestProp(RegrowthWorldFixture.Conn, x, y).Status.Should().Be(OpStatus.Ok);
    }

    private static (int X, int Y) FindBushWithClearEastLine()
    {
        ChunkWorld2D mirror = new(new ProceduralWorldGenerator(RegrowthWorldFixture.Seed), RegrowthWorldFixture.TileSize, 0.0008f);
        (int sx, int sy) = mirror.SpawnTile;
        for (int r = 10; r <= 90; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                    {
                        continue;
                    }

                    int x = sx + dx;
                    int y = sy + dy;
                    if (!mirror.TryGetPropAt(x, y, out MapProp prop) ||
                        prop.Type != MapPropType.Bush ||
                        !prop.Destructibility.IsDestructible)
                    {
                        continue;
                    }

                    bool clear = true;
                    for (int step = 1; step <= 3; step++)
                    {
                        MapTile tile = mirror.GetTileAtWorld(x + step, y);
                        if (tile.IsSolid || tile.Biome is BiomeType.ShallowWater or BiomeType.DeepOcean || mirror.HasActivePropAt(x + step, y))
                        {
                            clear = false;
                            break;
                        }
                    }

                    if (clear)
                    {
                        return (x, y);
                    }
                }
            }
        }

        throw new InvalidOperationException("No bush with 3 clear east tiles found near spawn.");
    }

    // Moves the fixture's player to the centre of the tile `tiles` east of the prop, on its row.
    internal static void StandTilesEastOf(AuthoritativeWorld world, int x, int y, int tiles)
    {
        world.TryGetSessionByConnection(RegrowthWorldFixture.Conn, out ConnectedPlayerSession? session).Should().BeTrue();
        world.Simulation.TryGetEntityByNetworkId(session!.PlayerNetworkId, out Entity player).Should().BeTrue();
        Vector2 at = new((x + tiles + 0.5f) * RegrowthWorldFixture.TileSize, (y + 0.5f) * RegrowthWorldFixture.TileSize);
        world.Simulation.Entities.SetTransform(player, new Transform2D(at));
    }
}
