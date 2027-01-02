// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Audio.Playback;
using Carbon.App.Rendering.Atmospherics.Biomes;
using Carbon.App.Rendering.Atmospherics.Particles;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.Rendering.World.Underground.Motherlode;
using Carbon.App.Rendering.World.Weathering;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Rift;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the places under the ground draw each frame.</summary>
public sealed class UndergroundFrameTests
{
    private const float TileSize = 32f;
    private static readonly RectangleF s_view = new(0f, 0f, 656f, 369f);

    [Fact]
    public void Each_place_has_its_own_air_and_a_rift_takes_its_sparks_from_the_crack()
    {
        BiomeParticles.ShedUnder(UndergroundPlace.Cave, MineKind.Stone).Length.Should().Be(1);
        BiomeParticles.ShedUnder(UndergroundPlace.Cave, MineKind.Stone)[0].Should().Be(new ParticleShed(AmbientParticleKind.CaveDrip, 10));
        BiomeParticles.ShedUnder(UndergroundPlace.Crypt, MineKind.Stone)[1].Should().Be(new ParticleShed(AmbientParticleKind.Wisp, 3));
        BiomeParticles.ShedUnder(UndergroundPlace.TowerArena, MineKind.Stone)[0].Kind.Should().Be(AmbientParticleKind.TorchDust);
        BiomeParticles.ShedUnder(UndergroundPlace.RiftRoom, MineKind.Stone).Length.Should().Be(0);
        BiomeParticles.ShedUnder(UndergroundPlace.None, MineKind.Stone).Length.Should().Be(0);
    }

    [Fact]
    public void A_cave_does_not_sound_like_a_volcano()
    {
        WorldSoundCues.AmbienceCue(BiomeKind.Cavern, night: false).Should().Be(AudioCueIds.AmbienceCave);
        WorldSoundCues.AmbienceCue(BiomeKind.Cavern, night: true).Should().Be(AudioCueIds.AmbienceCave);
        WorldSoundCues.AmbienceCue(BiomeKind.VolcanicAshland, night: false).Should().Be(AudioCueIds.AmbienceVolcanic);
    }

    [Theory]
    [InlineData(BiomeKind.GlowcapForest, "amb_glowcap", "step_grass")]
    [InlineData(BiomeKind.SunlessShore, "amb_sunless", "step_sand")]
    [InlineData(BiomeKind.CrystalForest, "amb_crystal", "step_snow")]
    [InlineData(BiomeKind.SeaOfFire, "amb_firesea", "step_stone")]
    public void Each_land_below_has_its_own_air_and_footfall(BiomeKind land, string ambience, string step)
    {
        WorldSoundCues.AmbienceCue(land, night: false).Should().Be(ambience);
        WorldSoundCues.StepCue(land, StructureKind.None, SwimState.Walking).Should().Be(step);
    }

    [Fact]
    public void Reduce_motion_halves_the_air_and_low_holds_a_third_of_it()
    {
        BiomeParticles.CountFor(30, GraphicsQuality.High, reduceMotion: true).Should().Be(15f);
        BiomeParticles.CountFor(30, GraphicsQuality.Low, reduceMotion: false).Should().Be(10f);
    }

    [Fact]
    public void A_landmark_takes_the_longest_south_facing_wall_of_four_tiles_or_more()
    {
        DrawnRock short3 = new(Row: 5, From: 2, Length: 3);
        DrawnRock long7 = new(Row: 5, From: 2, Length: 7);

        CaveLandmarks.TryFind(0, 0, in short3, out _).Should().BeFalse();
        CaveLandmarks.TryFind(0, 0, in long7, out CaveLandmark landmark).Should().BeTrue();
        (landmark.TileX, landmark.TileY, landmark.Width).Should().Be((3, 5, CaveLandmarks.Width));
    }

    [Fact]
    public void A_drop_waits_its_turn_and_lands_in_one_place_each_time()
    {
        (Vector2 landing, float part) = BiomeParticles.Drip(1, 2, 0, 10f);

        BiomeParticles.Drip(1, 2, 0, 10f).Should().Be((landing, part));
        part.Should().BeInRange(0f, 1f);
    }

    [Fact]
    public void Each_floor_band_of_five_cuts_the_tower_border_richer()
    {
        TowerBorder.BandOf(1).Should().Be(0);
        TowerBorder.BandOf(5).Should().Be(0);
        TowerBorder.BandOf(6).Should().Be(1);
        TowerBorder.BandOf(21).Should().Be(TowerBorder.Richest);
        TowerBorder.BandOf(500).Should().Be(TowerBorder.Richest);
    }

    [Fact]
    public void The_crack_crosses_the_room_from_wall_to_wall_clear_of_the_seal()
    {
        for (int room = 1; room <= RiftArenaLayout.RoomsPerZone; room++)
        {
            RiftCrack.PointAt(room, 0).X.Should().Be(0f);
            RiftCrack.PointAt(room, RiftCrack.Points - 1).X.Should().Be(RiftArenaLayout.RoomSize * TileSize);
            for (int i = 0; i < RiftCrack.Points; i++)
            {
                RiftCrack.PointAt(room, i).Y.Should().BeInRange(12f * TileSize, 16f * TileSize);
            }
        }
    }

    [Fact]
    public void A_frame_under_the_ground_allocates_nothing()
    {
        using GeometryCapture capture = new();
        ChunkWorld2D caves = new(new CavernWorldGenerator(1337UL, 0.0008f, TileSize), tileSize: TileSize);
        BiomeParticleField field = new();
        CaveEffects effects = new();
        List<PointLight> lights = new(64);
        ParticleScene scene = new(1f, s_view, GraphicsQuality.High, 0f, 0f, 1f, false, false, Wind: default, LeafWind: default);
        UndergroundSpot rift = new(UndergroundPlace.RiftRoom, 2);
        UndergroundSpot tower = new(UndergroundPlace.TowerArena, 0);
        Vector2 hero = new(10f * TileSize, 10f * TileSize);
        capture.Batch.Begin();

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, i =>
        {
            capture.Batch.End();
            capture.Batch.Begin();
            lights.Clear();
            ParticleScene now = scene with { Time = i * 0.016f };
            field.DrawUnder(capture.Batch, in now, new UndergroundSpot(UndergroundPlace.Cave, 0), lights);
            field.DrawUnder(capture.Batch, in now, new UndergroundSpot(UndergroundPlace.Crypt, 0), lights);
            field.DrawUnder(capture.Batch, in now, new UndergroundSpot(UndergroundPlace.TowerArena, 0), lights);
            effects.Draw(capture.Batch, caves, lights, in s_view, now.Time, false, true, true);
            ArenaFloorEffects.Draw(capture.Batch, in rift, 1, hero, TileSize, lights, now.Time, false, true);
            ArenaFloorEffects.Draw(capture.Batch, in tower, 25, hero, TileSize, lights, now.Time, false, true);
        });

        window.Bytes.Should().Be(0);
    }

    // One wall two tiles thick with open floor south of it.
    private readonly record struct DrawnRock(int Row, int From, int Length) : IRockMap
    {
        public bool IsRock(int tileX, int tileY) =>
            tileX >= this.From && tileX < this.From + this.Length && (tileY == this.Row || tileY == this.Row - 1);
    }
}
