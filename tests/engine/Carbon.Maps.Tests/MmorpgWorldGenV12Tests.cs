// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Navigation;
using Carbon.Maps.Noise;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Maps.Topography;
using Carbon.Testing;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class MmorpgWorldGenV12Tests
{
    private static readonly PropRegrowthRules s_regrowth = PropRegrowthRules.LoadEmbedded();

    private static readonly PointOfInterestKind[] s_expectedPois =
    [
        PointOfInterestKind.RiverVillage,
        PointOfInterestKind.MountainShrine,
        PointOfInterestKind.DesertVillage,
        PointOfInterestKind.SnowVillage,
        PointOfInterestKind.SwampVillage,
    ];

    [Fact]
    public void SimplexNoise2D_NegativeIntegerCoordinates_AreContinuous()
    {
        SimplexNoise2D noise = new(42UL);

        float a0 = noise.Evaluate(-1.001f, -2.001f);
        float a1 = noise.Evaluate(-1.0f, -2.0f);
        float a2 = noise.Evaluate(-0.999f, -1.999f);
        Assert.InRange(MathF.Abs(a1 - a0), 0f, 0.02f);
        Assert.InRange(MathF.Abs(a2 - a1), 0f, 0.02f);

        float b0 = noise.Evaluate(-16.001f, 3.5f);
        float b1 = noise.Evaluate(-16.0f, 3.5f);
        float b2 = noise.Evaluate(-15.999f, 3.5f);
        Assert.InRange(MathF.Abs(b1 - b0), 0f, 0.02f);
        Assert.InRange(MathF.Abs(b2 - b1), 0f, 0.02f);
    }

    [Fact]
    public void BiomePropResolver_DenseForest_UsesSqrt5LatticeWithoutGlobalRampStripping()
    {
        List<MapProp> spawned = [];
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                if (BiomePropResolver.TryResolveProp(
                    new PropTile(World: (x, y), Local: (x, y)),
                    new PropGround
                    {
                        Biome = BiomeKind.AncientForest,
                        Elevation = 0.52f,
                        FoliageDensity = 0.88f,
                        MineralNoise = 0.20f,
                        IsNearWater = false,
                        ZoneTier = 1,
                    },
                    tileSize: 32f,
                    42UL,
                    out MapProp prop))
                {
                    spawned.Add(prop);
                }
            }
        }

        Assert.True(spawned.Count >= 100, $"Expected dense ancient forest to populate freely, actual {spawned.Count}.");

        List<MapProp> trees = [];
        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i].Category == PropCategory.Flora && spawned[i].HasCanopy)
            {
                trees.Add(spawned[i]);
            }
        }

        for (int i = 0; i < trees.Count; i++)
        {
            for (int j = i + 1; j < trees.Count; j++)
            {
                int dx = trees[i].LocalTileX - trees[j].LocalTileX;
                int dy = trees[i].LocalTileY - trees[j].LocalTileY;
                float tileDist = MathF.Sqrt((dx * dx) + (dy * dy));
                Assert.True(tileDist >= 2.0f, $"Trees too close at ({trees[i].LocalTileX},{trees[i].LocalTileY}) and ({trees[j].LocalTileX},{trees[j].LocalTileY}).");
            }
        }
    }

    [Fact]
    public void Props_EnforceHarvestTiers_IndestructibleShrines_AndTickRespawn()
    {
        MapProp shrine = MapProp.Create(
            MapPropKind.AncientShrine,
            new PropSite((1, 1), new Vector2(48f, 48f)),
            24f,
            isSolid: true,
            new PropColors(Primary: 0x818CF8FFu, Secondary: 0x4338CAFFu),
            1.2f);
        Assert.False(shrine.Destructibility.IsDestructible);

        MapProp gold = MapProp.Create(
            MapPropKind.GoldVein,
            new PropSite((2, 2), new Vector2(80f, 80f)),
            20f,
            isSolid: true,
            new PropColors(Primary: 0xFFD700FFu, Secondary: 0xB8860BFFu),
            1f);
        Assert.Equal((byte)3, gold.Destructibility.HarvestTier);

        MapProp bush = MapProp.Create(
            MapPropKind.Bush,
            new PropSite((3, 3), new Vector2(112f, 112f)),
            14f,
            isSolid: false,
            new PropColors(Primary: 0x22C55EFFu, Secondary: 0x15803DFFu),
            1f);
        Assert.Equal((byte)0, bush.Destructibility.HarvestTier);

        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);

        int targetWorldX = 0;
        int targetWorldY = 0;
        int targetLocalX = 0;
        int targetLocalY = 0;
        int targetChunkX = 0;
        int targetChunkY = 0;
        MapProp found = default;
        bool hasProp = false;

        for (int cy = -1; cy <= 1 && !hasProp; cy++)
        {
            for (int cx = -1; cx <= 1 && !hasProp; cx++)
            {
                Chunk2D chunk = world.Chunks.GetOrCreate(cx, cy);
                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    MapProp candidate = chunk.Props[i];
                    if (candidate.Destructibility.IsDestructible && candidate.Destructibility.HarvestTier >= 1)
                    {
                        found = candidate;
                        targetChunkX = cx;
                        targetChunkY = cy;
                        targetLocalX = candidate.LocalTileX;
                        targetLocalY = candidate.LocalTileY;
                        targetWorldX = (cx * Chunk2D.Size) + candidate.LocalTileX;
                        targetWorldY = (cy * Chunk2D.Size) + candidate.LocalTileY;
                        hasProp = true;
                        break;
                    }
                }
            }
        }

        Assert.True(hasProp, "Expected at least one harvestable natural prop near origin.");

        byte weakTier = (byte)(found.Destructibility.HarvestTier - 1);
        Assert.False(world.PropEdits.Strikes.TryDamagePropAt(targetWorldX, targetWorldY, 500f, weakTier, respawnAtTick: 0UL, out MapProp blocked));
        Assert.False(blocked.Destructibility.IsDestroyed);

        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(targetWorldX, targetWorldY, 10_000f, found.Destructibility.HarvestTier, respawnAtTick: 120UL, out MapProp destroyed));
        Assert.True(destroyed.Destructibility.IsDestroyed);

        Assert.Equal(0, world.PropEdits.Regrowth.ProcessPropRespawns(119UL, s_regrowth, 30, null, null, null));
        Assert.Equal(1, world.PropEdits.Regrowth.ProcessPropRespawns(120UL, s_regrowth, 30, null, null, null));

        Chunk2D rebuilt = world.Chunks.GetOrCreate(targetChunkX, targetChunkY);
        int idx = rebuilt.Props.FindIndexAt(targetLocalX, targetLocalY);
        Assert.True(idx >= 0);
        Assert.False(rebuilt.Props[idx].Destructibility.IsDestroyed);
    }

    [Fact]
    public void RiverNetwork_RegionSeam512_IsContinuous()
    {
        // The river field is stamped out to 12.5 width-scaled tiles (ADR-032); beyond that a tile reads as far away.
        const float maxTrackableDistance = 12.5f;
        ProceduralWorldGenerator generator = new(42UL);
        for (int coord = -256; coord <= 256; coord += 4)
        {
            float dLeft = MathF.Min(generator.GetRiverDistance(511, coord), maxTrackableDistance);
            float dRight = MathF.Min(generator.GetRiverDistance(512, coord), maxTrackableDistance);
            Assert.True(MathF.Abs(dRight - dLeft) <= 2.5f, $"Horizontal seam jump at (511..512, {coord}): {dLeft} -> {dRight}");

            float dTop = MathF.Min(generator.GetRiverDistance(coord, 511), maxTrackableDistance);
            float dBottom = MathF.Min(generator.GetRiverDistance(coord, 512), maxTrackableDistance);
            Assert.True(MathF.Abs(dBottom - dTop) <= 2.5f, $"Vertical seam jump at ({coord}, 511..512): {dTop} -> {dBottom}");
        }
    }

    [Fact]
    public void Bridges_AllowFastWalkability_SpeedBonus_AndDryCollisionOverWater()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(99UL), tileSize: 32f);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);

        Chunk2D chunk = world.Chunks.GetOrCreate(0, 0);
        _ = chunk.Props.RemoveAll(static p => p.LocalTileX == 10 && p.LocalTileY == 10);
        chunk.SetTile(10, 10, new MapTile(BiomeKind.ShallowWater, 0.10f, 0.5f, 0.5f, false, 0));
        StructureTile bridge = TestStructures.Blueprint(StructureKind.WoodBridge);
        world.Buildings.PlaceStructure(10, 10, in bridge);

        Assert.True(world.Buildings.Bridges.IsBridgeAt(10, 10));
        Assert.Equal(TileWalkability.WalkableFast, world.NavGrid.GetWalkability(10, 10));

        Vector2 bridgeCenter = new(10.5f * 32f, 10.5f * 32f);
        Assert.Equal(1.0f, world.Physics.GetMoveSpeedMultiplier(bridgeCenter));
        Assert.False(world.Physics.ResolveCircleCollision(ref bridgeCenter, 8f, uint.MaxValue, out _));
    }

    [Fact]
    public void WorldProgression_ScalesStarterToEndgameAndPlansActiveLandmarks()
    {
        Assert.True(ZoneProgression.GetStarterWeight(42UL, 0, 0) > 0.90f);
        Assert.Equal((byte)0, ZoneProgression.GetZoneTier(42UL, 0, 0));
        Assert.Equal((byte)1, ZoneProgression.GetZoneTier(42UL, 1000, 0));
        Assert.Equal((byte)2, ZoneProgression.GetZoneTier(42UL, 2000, 0));
        Assert.Equal((byte)3, ZoneProgression.GetZoneTier(42UL, 3600, 3600));

        for (int i = 0; i < s_expectedPois.Length; i++)
        {
            Assert.NotNull(LandmarkPlanners.Get(s_expectedPois[i]));
        }

        ProceduralWorldGenerator generator = new(42UL);
        bool sawPoi = false;
        for (int sy = -10; sy <= 10 && !sawPoi; sy++)
        {
            for (int sx = -10; sx <= 10; sx++)
            {
                PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                if (Array.IndexOf(s_expectedPois, poi.Type) >= 0)
                {
                    LandmarkLayout layout = generator.Landmarks.GetLayout(sx, sy);
                    Assert.True(layout.Plots.Length > 0);
                    sawPoi = true;
                    break;
                }
            }
        }

        Assert.True(sawPoi, "Expected at least one functional POI in [-10..10] sites.");
    }
}
