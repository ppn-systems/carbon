// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Monsters;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-228 D11: nothing spawns behind a cracked wall that still stands.</summary>
public sealed class HiddenChamberSpawnSurfaceTests
{
    [Fact]
    public void AClosedChamber_TakesNoMonster_AndAnOpenedOneDoes()
    {
        CavernWorldGenerator caverns = new(1337UL);
        HiddenChamberSite chamber = FirstChamber(caverns);
        ChunkWorld2D world = new(caverns);
        foreach ((int x, int y) in chamber.Wall.AddRange(chamber.Floor))
        {
            _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
        }

        HiddenChamberSpawnSurface surface = new(world, new OpenGround());
        (int fx, int fy) = chamber.Floor[0];
        Vector2 behind = TileSpace.Middle(fx, fy, world.TileSize);

        surface.TrySampleSpawnBiome(behind, out _).Should().BeFalse();
        surface.TrySampleGroupBiome(behind, out _).Should().BeFalse();

        (int wx, int wy) = chamber.Wall[0];
        world.PropEdits.Strikes.TryDamagePropAt(wx, wy, 100_000f, toolHarvestTier: 3, respawnAtTick: 0UL, out _).Should().BeTrue();

        surface.TrySampleSpawnBiome(behind, out _).Should().BeTrue();
    }

    private static HiddenChamberSite FirstChamber(CavernWorldGenerator caverns)
    {
        for (int cy = -4; cy <= 4; cy++)
        {
            for (int cx = -4; cx <= 4; cx++)
            {
                if (caverns.HiddenChamberOf(cx, cy) is { } chamber)
                {
                    return chamber;
                }
            }
        }

        throw new System.InvalidOperationException("The seed has no hidden chamber near its start.");
    }

    private sealed class OpenGround : ISpawnSurface
    {
        public bool TrySampleSpawnBiome(Vector2 worldPosition, out BiomeKind biome)
        {
            biome = BiomeKind.Cavern;
            return true;
        }
    }
}
