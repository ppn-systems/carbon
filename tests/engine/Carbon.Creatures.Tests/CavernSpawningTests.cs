// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

public sealed class CavernSpawningTests
{
    [Fact]
    public void SpawningConfig_ForDungeon_AppliesSlowerRespawnLowerDensityAndNeutralizesNightSurges()
    {
        SpawningConfig baseConfig = CreatureTestData.LoadSpawning();
        SpawningConfig dungeon = baseConfig.ForDungeon();

        dungeon.SafeZoneRadius.Should().Be(0f);
        dungeon.PlayerBudget.Should().Be(26);
        dungeon.FillHalfTicks.Should().Be(900U);
        dungeon.RefillPerMinute.Should().Be(8f);
        dungeon.RefillBurst.Should().Be(8);
        dungeon.PackSpawnChance.Should().Be(0.20f);
        dungeon.MaxPackExtra.Should().Be(1);
        dungeon.Night.DensityMultiplier.Should().Be(1f);
        dungeon.Night.StatMultiplier.Should().Be(1f);
        dungeon.BossLairs.Should().BeNull();
        dungeon.LandBossLairs.Should().BeEmpty();

        SpawnTable cavernTable = dungeon.SpawnTables.Single(t => t.Biome == BiomeKind.Cavern);
        cavernTable.Entries.Count.Should().BeGreaterThanOrEqualTo(10);
    }

    [Fact]
    public void ChunkWorldSpawnSurface_Caverns_BlocksExitSafeZoneAndWallsWhileAllowingDeepFloor()
    {
        CavernWorldGenerator generator = new(1337UL);
        CaveEntranceSite site = default;
        for (int cy = -5; cy <= 5 && !site.Exists; cy++)
        {
            for (int cx = -5; cx <= 5 && !site.Exists; cx++)
            {
                site = generator.Caves.GetCell(cx, cy);
            }
        }

        site.Exists.Should().BeTrue();
        ChunkWorld2D world = new(generator);
        ChunkWorldSpawnSurface surface = new(world, villageSafeMarginTiles: 20, caveExitSafeMarginTiles: 8);

        Vector2 exitPos = new((site.TileX + 0.5f) * world.TileSize, (site.TileY + 0.5f) * world.TileSize);
        surface.TrySampleSpawnBiome(exitPos, out _).Should().BeFalse("monsters must not spawn right on top of the CaveExit ladder");

        Vector2 wallPos = new((site.TileX + 90 + 0.5f) * world.TileSize, (site.TileY + 0.5f) * world.TileSize);
        surface.TrySampleSpawnBiome(wallPos, out _).Should().BeFalse("monsters cannot spawn inside solid cavern rock");

        bool foundValidDeepTile = false;
        for (int dy = -60; dy <= 60 && !foundValidDeepTile; dy++)
        {
            for (int dx = -60; dx <= 60 && !foundValidDeepTile; dx++)
            {
                if ((dx * dx) + (dy * dy) <= 10 * 10)
                {
                    continue;
                }

                int tx = site.TileX + dx;
                int ty = site.TileY + dy;
                MapTile tile = generator.SampleTile(tx, ty);
                if (tile.IsSolid)
                {
                    continue;
                }

                Vector2 pos = new((tx + 0.5f) * world.TileSize, (ty + 0.5f) * world.TileSize);
                if (surface.TrySampleSpawnBiome(pos, out BiomeKind biome))
                {
                    biome.Should().Be(BiomeKind.Cavern);
                    foundValidDeepTile = true;
                }
            }
        }

        foundValidDeepTile.Should().BeTrue("walkable cavern tiles beyond the exit safe zone must support random monster spawning");
    }

    [Fact]
    public void CavernSpawnTable_IncludesAllFourSubterraneanSignatureMonsters()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig config = CreatureTestData.LoadSpawning();
        SpawnTable cavernTable = config.SpawnTables.Single(t => t.Biome == BiomeKind.Cavern);

        string[] expectedSubterranean = ["blood_bat", "crypt_spider", "bone_stalker", "abyss_gazer"];
        foreach (string id in expectedSubterranean)
        {
            cavernTable.Entries.Should().Contain(e => e.Monster == id, $"Cavern should spawn '{id}'");
            catalog.TryGetIndex(id, out ushort index).Should().BeTrue();
            MonsterDefinition def = catalog.GetDefinition(index);
            def.PreferredBiomes.Should().Contain(BiomeKind.Cavern);
            def.ArchetypeId.Should().BeInRange(141, 144);
        }
    }

    [Fact]
    public void CryptWardenBossAndCavernBossLairSource_AreConfiguredAndResolveGrandHallAnchor()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig config = CreatureTestData.LoadSpawning();

        catalog.TryGetIndex("crypt_warden", out ushort bossIndex).Should().BeTrue();
        MonsterDefinition boss = catalog.GetDefinition(bossIndex);
        boss.IsBoss.Should().BeTrue();
        boss.ArchetypeId.Should().Be(145);
        boss.PreferredBiomes.Should().Contain(BiomeKind.Cavern);

        config.CavernBossLairs.Should().NotBeNull();
        config.CavernBossLairs!.Monster.Should().Be("crypt_warden");

        CavernWorldGenerator cavern = new(1337UL);
        CaveEntranceSite site = default;
        for (int cy = -5; cy <= 5 && !site.Exists; cy++)
        {
            for (int cx = -5; cx <= 5 && !site.Exists; cx++)
            {
                site = cavern.Caves.GetCell(cx, cy);
            }
        }

        site.Exists.Should().BeTrue();
        CavernBossLairSource lairSource = new(cavern, 32f);
        lairSource.CellSize.Should().Be(cavern.PocketStride * 32f);
        lairSource.TryGetLair(site.CellX, site.CellY, out Vector2 anchor).Should().BeTrue();
        cavern.TryGetPocketGrandHall(site.CellX, site.CellY, out (int TileX, int TileY) bossTile, out _).Should().BeTrue();
        anchor.Should().Be(new Vector2((bossTile.TileX + 0.5f) * 32f, (bossTile.TileY + 0.5f) * 32f));

        WorldSimulation sim = new(tickRate: 30);
        ChunkWorld2D world = new(cavern);
        CreatureSystems systems = CreatureSystems.Register(
            sim,
            catalog,
            config.ForDungeon(),
            new SpawnGround(new ChunkWorldSpawnSurface(world), Vector2.Zero),
            TestGameplayKeys.Entropy(1337UL),
            new CreatureHooks(new TestCreatureAttackEffects()),
            new LairSources(Cavern: new CavernBossLairSource(cavern, 32f)));
        systems.BossLairs.Should().BeNull();
        systems.CavernBossLairs.Should().NotBeNull();
    }
}
