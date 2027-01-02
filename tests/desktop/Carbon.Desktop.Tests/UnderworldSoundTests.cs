// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Audio.Environment;
using Carbon.App.Audio.Playback;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;
using Carbon.Maps.Generators;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the underworld and its lava sound like.</summary>
public sealed class UnderworldSoundTests
{
    private const uint Seed = 12345;

    [Theory]
    [InlineData(BiomeKind.GlowcapForest, AudioCueIds.AmbienceGlowcap)]
    [InlineData(BiomeKind.SunlessShore, AudioCueIds.AmbienceSunless)]
    [InlineData(BiomeKind.CrystalForest, AudioCueIds.AmbienceCrystal)]
    [InlineData(BiomeKind.SeaOfFire, AudioCueIds.AmbienceFireSea)]
    public void Each_region_has_its_own_sound_of_place_and_all_share_one_piece(BiomeKind region, string ambience)
    {
        WorldSoundCues.AmbienceCue(region, night: false).Should().Be(ambience);
        WorldSoundCues.ExplorationMusic(WorldKind.Dungeon, arena: false, region, night: false)
            .Should().Be(AudioCueIds.MusicUnderworld);
    }

    [Fact]
    public void A_cave_keeps_the_dungeons_theme()
    {
        WorldSoundCues.ExplorationMusic(WorldKind.Dungeon, arena: false, BiomeKind.Cavern, night: false)
            .Should().Be(AudioCueIds.MusicDungeon);
    }

    [Fact]
    public void Lava_is_heard_from_the_nearest_tile_of_it_and_not_from_far_off()
    {
        var world = new ChunkWorld2D(new UnderworldWorldGenerator(Seed));
        (int X, int Y) lava = FindLava(world);

        Vector2? beside = LavaSearch.Nearest(world, lava.X, lava.Y);

        beside.Should().Be(new Vector2((lava.X + 0.5f) * world.TileSize, (lava.Y + 0.5f) * world.TileSize));
        LavaSearch.Nearest(new ChunkWorld2D(new ProceduralWorldGenerator(Seed)), 0, 0).Should().BeNull("the land above has no lava");
    }

    private static (int X, int Y) FindLava(ChunkWorld2D world)
    {
        for (int r = 1; r < 600; r++)
        {
            for (int dy = -r; dy <= r; dy += 4)
            {
                for (int dx = -r; dx <= r; dx += 4)
                {
                    if (BiomeLand.IsLava(world.Ground.PeekTile(dx, dy)))
                    {
                        return (dx, dy);
                    }
                }
            }
        }

        throw new Xunit.Sdk.XunitException("No lava near the hub.");
    }
}
