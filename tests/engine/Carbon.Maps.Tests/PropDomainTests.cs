// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class PropDomainTests
{
    [Fact]
    public void PropDestructibility_EncapsulatesDurabilityAndDamage()
    {
        PropDestructibility destruct = PropDestructibility.Create(durability: 100f, harvestTier: 1);

        Assert.True(destruct.IsDestructible);
        Assert.False(destruct.IsDestroyed);
        Assert.Equal(100f, destruct.MaxDurability);
        Assert.Equal(100f, destruct.CurrentDurability);
        Assert.Equal(1f, destruct.HealthPercentage);

        // Inflict partial damage
        PropDestructibility damaged = destruct.ApplyDamage(40f);
        Assert.Equal(60f, damaged.CurrentDurability);
        Assert.False(damaged.IsDestroyed);
        Assert.Equal(0.6f, damaged.HealthPercentage, precision: 3);

        // Inflict lethal damage
        PropDestructibility destroyed = damaged.ApplyDamage(70f);
        Assert.Equal(0f, destroyed.CurrentDurability);
        Assert.True(destroyed.IsDestroyed);
        Assert.Equal(0f, destroyed.HealthPercentage);
    }

    [Fact]
    public void MapProp_DifferentiatesTrunkCollisionFromCanopyPassage()
    {
        // Oak Tree located at (100, 100)
        // Trunk collision radius = 8f, Overhead canopy radius = 42f, CanopyOffsetY = -22f
        MapProp oak = new(
            Type: MapPropKind.OakTree,
            Category: PropCategory.Flora,
            Destructibility: PropDestructibility.Create(100f, 1),
            LocalTileX: 3,
            LocalTileY: 3,
            WorldPositionX: 100f,
            WorldPositionY: 100f,
            Radius: 42f,
            CollisionRadius: 8f,
            CanopyRadius: 42f,
            CanopyOffsetY: -22f,
            IsSolid: true,
            ColorPrimary: 0x166534FF,
            ColorSecondary: 0x78350FFF, Scale: 1f);

        Assert.True(oak.HasCollision);
        Assert.True(oak.HasCanopy);
        Assert.Equal(8f, oak.CollisionRadius);
        Assert.Equal(42f, oak.CanopyRadius);
    }

    [Fact]
    public void ChunkWorld2D_ResolveCircleCollision_PermitsCanopyPassageWhileBlockingTrunk()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: 32f);

        // Load chunks around origin
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);
        Data.Chunk2D chunk = world.Chunks.GetOrCreate(0, 0);

        // Place a custom test tree at (200, 200)
        MapProp testTree = new(
            Type: MapPropKind.OakTree,
            Category: PropCategory.Flora,
            Destructibility: PropDestructibility.Create(100f, 1),
            LocalTileX: 6,
            LocalTileY: 6,
            WorldPositionX: 200f,
            WorldPositionY: 200f,
            Radius: 42f,
            CollisionRadius: 8f,
            CanopyRadius: 42f,
            CanopyOffsetY: -22f,
            IsSolid: true,
            ColorPrimary: 0x166534FF,
            ColorSecondary: 0x78350FFF, Scale: 1f);
        chunk.Props.Add(testTree);

        // 1. Entity walking under canopy at (200, 180) -> 20px from trunk (outside collision radius 8 + 7 = 15)
        Vector2 canopyPos = new(200f, 180f);
        bool collidedCanopy = world.Physics.ResolveCircleCollision(ref canopyPos, radius: 7f, uint.MaxValue, out _);
        Assert.False(collidedCanopy);
        Assert.Equal(new Vector2(200f, 180f), canopyPos); // Position unchanged, player walks freely!

        // 2. Entity trying to step directly on the trunk/stump base -> 5px from CollisionCenter (inside 15px radius)
        Vector2 trunkPos = testTree.CollisionCenter + new Vector2(0f, 5f);
        bool collidedTrunk = world.Physics.ResolveCircleCollision(ref trunkPos, radius: 7f, uint.MaxValue, out _);
        Assert.True(collidedTrunk);
        // Entity should be pushed out along Y axis to at least 15px distance from CollisionCenter
        float newDist = Vector2.Distance(trunkPos, testTree.CollisionCenter);
        Assert.True(newDist >= 14.99f);
    }

    [Fact]
    public void A_cactus_drawn_above_its_origin_lifts_its_collider_with_it()
    {
        MapProp cactus = MapProp.Create(
            MapPropKind.Cactus,
            new PropSite((3, 3), new Vector2(100f, 100f)),
            20f,
            isSolid: true,
            new PropColors(Primary: 0x166534FF, Secondary: 0x78350FFF));

        Assert.True(cactus.StandsOnOrigin);
        Assert.Equal(new Vector2(100f, 100f - (cactus.CollisionRadius * 0.5f)), cactus.CollisionCenter);
    }

    [Fact]
    public void MapProp_ComputesGroundFootprintY_ForDepthSorting()
    {
        // Oak Tree at (100, 100) with scale 1.0f
        MapProp oak = new(
            Type: MapPropKind.OakTree,
            Category: PropCategory.Flora,
            Destructibility: PropDestructibility.Create(100f, 1),
            LocalTileX: 3,
            LocalTileY: 3,
            WorldPositionX: 100f,
            WorldPositionY: 100f,
            Radius: 42f,
            CollisionRadius: 8f,
            CanopyRadius: 42f,
            CanopyOffsetY: -22f,
            IsSolid: true,
            ColorPrimary: 0x166534FF,
            ColorSecondary: 0x78350FFF,
            Scale: 1.0f);

        // Ground footprint Y should be worldY + (14f * scale) = 114f
        Assert.Equal(114f, oak.GroundFootprintY);

        // Entity standing north of the tree base (feet at Y = 95f)
        float northPlayerFootY = 95f;
        Assert.True(northPlayerFootY < oak.GroundFootprintY, "North entity must have smaller FootY to be rendered behind trunk");

        // Entity standing south of the tree base (feet at Y = 125f)
        float southPlayerFootY = 125f;
        Assert.True(southPlayerFootY > oak.GroundFootprintY, "South entity must have larger FootY to be rendered in front of trunk");

        // Mineral deposit at (50, 50) with radius 16f
        MapProp ore = new(
            Type: MapPropKind.CopperVein,
            Category: PropCategory.Mineral,
            Destructibility: PropDestructibility.Create(200f, 1),
            LocalTileX: 1,
            LocalTileY: 1,
            WorldPositionX: 50f,
            WorldPositionY: 50f,
            Radius: 16f,
            CollisionRadius: 16f,
            CanopyRadius: 0f,
            CanopyOffsetY: 0f,
            IsSolid: true,
            ColorPrimary: 0xB45309FF,
            ColorSecondary: 0xFDE68AFF,
            Scale: 1.0f);

        Assert.Equal(66f, ore.GroundFootprintY);

        // Birch Tree at (200, 200) with scale 1.0f -> footprint at 200 + 22 = 222f
        MapProp birch = new(
            Type: MapPropKind.BirchTree,
            Category: PropCategory.Flora,
            Destructibility: PropDestructibility.Create(80f, 1),
            LocalTileX: 6,
            LocalTileY: 6,
            WorldPositionX: 200f,
            WorldPositionY: 200f,
            Radius: 36f,
            CollisionRadius: 8f,
            CanopyRadius: 36f,
            CanopyOffsetY: -22f,
            IsSolid: true,
            ColorPrimary: 0x15803DFF,
            ColorSecondary: 0xE2E8F0FF,
            Scale: 1.0f);

        Assert.Equal(222f, birch.GroundFootprintY);
    }

    [Fact]
    public void GroundYSorting_MaintainsCorrectDepthOrderingBetweenEntitiesAndObstacles()
    {
        // Oak Tree at (100, 100) -> GroundFootprintY = 114f
        MapProp oak = new(
            Type: MapPropKind.OakTree,
            Category: PropCategory.Flora,
            Destructibility: PropDestructibility.Create(100f, 1),
            LocalTileX: 3,
            LocalTileY: 3,
            WorldPositionX: 100f,
            WorldPositionY: 100f,
            Radius: 42f,
            CollisionRadius: 8f,
            CanopyRadius: 42f,
            CanopyOffsetY: -22f,
            IsSolid: true,
            ColorPrimary: 0x166534FF,
            ColorSecondary: 0x78350FFF,
            Scale: 1.0f);

        // Simulation items list
        List<(float SortY, string Id)> renderList = new(4);

        // Case 1: Player stands BEHIND tree (North, center Y = 80, foot Y = 90)
        float playerBehindFootY = 90f;
        renderList.Clear();
        renderList.Add((oak.GroundFootprintY, "TreeTrunk"));
        renderList.Add((playerBehindFootY, "PlayerAvatar"));
        renderList.Sort((a, b) => a.SortY.CompareTo(b.SortY));

        // When player is behind, Player must be rendered first, Tree trunk on top
        Assert.Equal("PlayerAvatar", renderList[0].Id);
        Assert.Equal("TreeTrunk", renderList[1].Id);

        // Case 2: Player moves in FRONT of tree (South, center Y = 120, foot Y = 130)
        float playerInFrontFootY = 130f;
        renderList.Clear();
        renderList.Add((oak.GroundFootprintY, "TreeTrunk"));
        renderList.Add((playerInFrontFootY, "PlayerAvatar"));
        renderList.Sort((a, b) => a.SortY.CompareTo(b.SortY));

        // When player is in front, Tree trunk rendered first, Player rendered on top
        Assert.Equal("TreeTrunk", renderList[0].Id);
        Assert.Equal("PlayerAvatar", renderList[1].Id);
    }

    [Fact]
    public void BiomePropResolver_FoliageDensity_EnforcesMeadowClearingsAndDenseCopses()
    {
        ulong seed = 1337UL;

        // In LushPlains, low foliage density (< 0.48f) must guarantee open meadows (0 trees)
        int clearingTreeCount = 0;
        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                if (BiomePropResolver.TryResolveProp(
                    new PropTile(World: (x, y), Local: (x, y)),
                    new PropGround
                    {
                        Biome = Biomes.BiomeKind.LushPlains,
                        Elevation = 0.40f,
                        FoliageDensity = 0.25f,
                        MineralNoise = 0.10f,
                        IsNearWater = false,
                        ZoneTier = 1,
                    },
                    tileSize: 32f,
                    seed,
                    out MapProp prop) && prop.IsSolid)
                {
                    clearingTreeCount++;
                }
            }
        }

        Assert.Equal(0, clearingTreeCount);

        // High foliage density (>= 0.72f) must produce trees in valid slots
        int copseTreeCount = 0;
        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                if (BiomePropResolver.TryResolveProp(
                    new PropTile(World: (x, y), Local: (x, y)),
                    new PropGround
                    {
                        Biome = Biomes.BiomeKind.LushPlains,
                        Elevation = 0.40f,
                        FoliageDensity = 0.85f,
                        MineralNoise = 0.10f,
                        IsNearWater = false,
                        ZoneTier = 1,
                    },
                    tileSize: 32f,
                    seed,
                    out MapProp prop) && prop.IsSolid)
                {
                    copseTreeCount++;
                }
            }
        }

        Assert.True(copseTreeCount > 0, "High foliage density copse must contain trees.");
    }

    [Fact]
    public void BiomePropResolver_MineralVein_EnforcesCleanGroundAndClustersInActiveVeins()
    {
        ulong seed = 9999UL;

        // Normal ground with low mineral noise (< 0.68f) must have ZERO mineral ores
        int barrenOreCount = 0;
        for (int y = 0; y < 30; y++)
        {
            for (int x = 0; x < 30; x++)
            {
                if (BiomePropResolver.TryResolveProp(
                    new PropTile(World: (x, y), Local: (x % 32, y % 32)),
                    new PropGround
                    {
                        Biome = Biomes.BiomeKind.RedMesa,
                        Elevation = 0.60f,
                        FoliageDensity = 0.20f,
                        MineralNoise = 0.30f,
                        IsNearWater = false,
                        ZoneTier = 1,
                    },
                    tileSize: 32f,
                    seed,
                    out MapProp prop) && prop.Type is MapPropKind.CopperVein or MapPropKind.IronVein or MapPropKind.EmberiteVein or MapPropKind.GoldVein)
                {
                    barrenOreCount++;
                }
            }
        }

        Assert.Equal(0, barrenOreCount);

        // Active geological vein (mineral noise >= 0.70f in highlands) must spawn concentrated ore nodes
        int veinOreCount = 0;
        for (int y = 0; y < 10; y++)
        {
            for (int x = 0; x < 10; x++)
            {
                if (BiomePropResolver.TryResolveProp(
                    new PropTile(World: (x, y), Local: (x, y)),
                    new PropGround
                    {
                        Biome = Biomes.BiomeKind.RedMesa,
                        Elevation = 0.60f,
                        FoliageDensity = 0.20f,
                        MineralNoise = 0.85f,
                        IsNearWater = false,
                        ZoneTier = 1,
                    },
                    tileSize: 32f,
                    seed,
                    out MapProp prop) && prop.Type is MapPropKind.CopperVein or MapPropKind.IronVein or MapPropKind.EmberiteVein or MapPropKind.GoldVein)
                {
                    veinOreCount++;
                }
            }
        }

        Assert.True(veinOreCount >= 2, $"Active geological vein must spawn clustered ore nodes (found {veinOreCount}).");
    }

    [Fact]
    public void BiomePropResolver_WaterClearance_KeepsRiverbanksClearOfSolidObstacles()
    {
        ulong seed = 42UL;

        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                if (BiomePropResolver.TryResolveProp(
                    new PropTile(World: (x, y), Local: (x, y)),
                    new PropGround
                    {
                        Biome = Biomes.BiomeKind.AncientForest,
                        Elevation = 0.40f,
                        FoliageDensity = 0.90f,
                        MineralNoise = 0.90f,
                        IsNearWater = true,
                        ZoneTier = 1,
                    },
                    tileSize: 32f,
                    seed,
                    out MapProp prop))
                {
                    Assert.False(prop.IsSolid, "Riverbank tiles must remain free of solid tree trunks and boulders.");
                }
            }
        }
    }

    [Theory]
    [InlineData(Biomes.BiomeKind.Cavern, MapPropKind.AncientShrine, 0, 34f)]
    [InlineData(Biomes.BiomeKind.Cavern, MapPropKind.Boulder, 0, 21f)]
    [InlineData(Biomes.BiomeKind.RedMesa, MapPropKind.StarfallVein, BiomePropResolver.StarfallBandTiles, 21f)]
    public void BiomePropResolver_PropsOutsideTheBiomeTables_KeepTheirSizeAndScale(
        Biomes.BiomeKind biome,
        MapPropKind type,
        int originX,
        float baseRadius)
    {
        List<MapProp> placed = [];
        for (int y = 0; y < 200; y++)
        {
            for (int x = originX; x < originX + 200; x++)
            {
                if (BiomePropResolver.TryResolveProp(
                    new PropTile(World: (x, y), Local: (x % 32, y % 32)),
                    new PropGround
                    {
                        Biome = biome,
                        Elevation = 0.40f,
                        FoliageDensity = 0.90f,
                        MineralNoise = 0.90f,
                        IsNearWater = false,
                        ZoneTier = 1,
                    },
                    tileSize: 32f,
                    7UL,
                    out MapProp prop) && prop.Type == type)
                {
                    placed.Add(prop);
                }
            }
        }

        Assert.NotEmpty(placed);
        Assert.All(placed, prop =>
        {
            Assert.InRange(prop.Radius, baseRadius * 0.92f, baseRadius * 1.18f);
            Assert.Equal(type == MapPropKind.AncientShrine ? 1.3f : prop.Radius / baseRadius, prop.Scale, 0.0001f);
            Assert.True(prop.IsSolid);
        });
    }
}
