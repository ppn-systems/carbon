// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Tests;

/// <summary>
/// Verifies random monster elite tiers, boss multi-phase profiles, 16-target <see cref="AttackHitList"/> capacity,
/// and multi-biome land boss lairs (<c>crimson_overlord</c>, <c>glacial_titan</c>) (ADR-048).
/// </summary>
public sealed class MonsterRankAndBossTests
{
    private static readonly MonsterRanksConfig s_ranks = CreatureTestData.LoadSpawning().Ranks;

    [Fact]
    public void RollRank_RespectsBossInvariantAndMonotonicEliteDistribution()
    {
        MonsterRankPolicy.RollRank(s_ranks, isBoss: true, isEliteSpecies: false, originDistance: 0f, isNight: false, roll01: 0f)
            .Should().Be(MonsterRank.Boss);

        MonsterRankPolicy.RollRank(s_ranks, isBoss: false, isEliteSpecies: true, originDistance: 100f, isNight: false, roll01: 0.99f)
            .Should().Be(MonsterRank.Elite, "elite archetypes never roll below Elite");
        MonsterRankPolicy.RollRank(s_ranks, isBoss: false, isEliteSpecies: true, originDistance: 6000f, isNight: true, roll01: 0.01f)
            .Should().Be(MonsterRank.Mythic);

        MonsterRankPolicy.RollRank(s_ranks, isBoss: false, isEliteSpecies: false, originDistance: 200f, isNight: false, roll01: 0.99f)
            .Should().Be(MonsterRank.Normal);
        MonsterRankPolicy.RollRank(s_ranks, isBoss: false, isEliteSpecies: false, originDistance: 4000f, isNight: true, roll01: 0.001f)
            .Should().Be(MonsterRank.Mythic);
    }

    [Fact]
    public void ApplyRank_IncreasesStatsXpLootRollsProcBonusAndTitles()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        MonsterScaling scaling = new(CreatureTestData.LoadSpawning());
        catalog.TryGetIndex("wild_slime", out ushort slimeIdx).Should().BeTrue();
        ScaledMonsterStats baseStats = scaling.Compute(400f, isNight: false, catalog.GetDefinition(slimeIdx));

        ScaledMonsterStats normal = MonsterRankPolicy.ApplyRank(s_ranks, in baseStats, MonsterRank.Normal);
        ScaledMonsterStats elite = MonsterRankPolicy.ApplyRank(s_ranks, in baseStats, MonsterRank.Elite);
        ScaledMonsterStats mythic = MonsterRankPolicy.ApplyRank(s_ranks, in baseStats, MonsterRank.Mythic);

        elite.MaxHealth.Should().BeGreaterThan(normal.MaxHealth);
        mythic.MaxHealth.Should().BeGreaterThan(elite.MaxHealth);
        mythic.Damage.Should().BeGreaterThan(elite.Damage);
        mythic.Armor.Should().BeGreaterThan(normal.Armor);

        MonsterRankPolicy.GetExperienceMultiplier(s_ranks, MonsterRank.Mythic).Should().BeGreaterThan(MonsterRankPolicy.GetExperienceMultiplier(s_ranks, MonsterRank.Elite));
        MonsterRankPolicy.GetBonusLootRolls(s_ranks, MonsterRank.Normal).Should().Be(0);
        MonsterRankPolicy.GetBonusLootRolls(s_ranks, MonsterRank.Mythic).Should().Be(3);
        MonsterRankPolicy.GetStatusProcLevelBonus(s_ranks, MonsterRank.Champion).Should().BeGreaterThan(0);
    }

    [Fact]
    public void AttackHitList_SupportsUpToSixteenDistinctEntities()
    {
        AttackHitList list = default;
        for (int i = 1; i <= 18; i++)
        {
            list = list.With(new Entity(i, 1));
        }

        list.Count.Should().Be(AttackHitList.Capacity);
        list.IsFull.Should().BeTrue();
        list.Contains(new Entity(1, 1)).Should().BeTrue();
        list.Contains(new Entity(16, 1)).Should().BeTrue();
        list.Contains(new Entity(17, 1)).Should().BeFalse();
    }

    [Fact]
    public void BossesAndLandLairs_AreConfiguredWithPhaseGatesAndBiomes()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig spawning = CreatureTestData.LoadSpawning();

        spawning.LandBossLairs.Should().HaveCountGreaterThanOrEqualTo(2);
        spawning.LandBossLairs.Should().Contain(l => l.Monster == "crimson_overlord");
        spawning.LandBossLairs.Should().Contain(l => l.Monster == "glacial_titan");

        foreach (string bossId in new[] { "abyss_leviathan", "crimson_overlord", "glacial_titan", "elder_rootwarden", "mire_matriarch", "tempest_roc" })
        {
            catalog.TryGetIndex(bossId, out ushort idx).Should().BeTrue($"boss '{bossId}' exists in monsters.json");
            MonsterDefinition boss = catalog.GetDefinition(idx);
            boss.IsBoss.Should().BeTrue();
            boss.Attacks.Count.Should().BeGreaterThanOrEqualTo(4);

            bool hasPhaseSkill = false;
            bool hasFanOrUtility = false;
            for (int i = 0; i < boss.Attacks.Count; i++)
            {
                AttackProfileDefinition prof = boss.Attacks[i];
                if (prof.MaxHpFraction is > 0f and < 1f)
                {
                    hasPhaseSkill = true;
                }

                if (prof.ProjectileCount > 1 || prof.SelfHealFraction > 0f || prof.SummonCount > 0)
                {
                    hasFanOrUtility = true;
                }
            }

            hasPhaseSkill.Should().BeTrue($"{bossId} must have at least one HP-phase-gated skill");
            hasFanOrUtility.Should().BeTrue($"{bossId} must have multi-projectile or utility phase skills");
        }
    }

    [Fact]
    public void LandBossLairSource_OnlySpawnsInMatchingBiomesOutsideOrigin()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), 32f, 0.0008f);
        SpawningConfig spawning = CreatureTestData.LoadSpawning();
        BossLairConfig crimsonCfg = spawning.LandBossLairs[0];
        BossLairConfig fullChanceCfg = new()
        {
            Monster = crimsonCfg.Monster,
            Biomes = crimsonCfg.Biomes,
            LairChance = 1f,
            ActivationRadius = crimsonCfg.ActivationRadius,
            RespawnTicks = crimsonCfg.RespawnTicks,
            IdleDespawnTicks = crimsonCfg.IdleDespawnTicks,
            CombatGraceTicks = crimsonCfg.CombatGraceTicks
        };

        LandBossLairSource source = new(world, fullChanceCfg);
        HashSet<BiomeKind> expected = [];
        for (int i = 0; i < crimsonCfg.Biomes.Count; i++)
        {
            expected.Add(Enum.Parse<BiomeKind>(crimsonCfg.Biomes[i], ignoreCase: true));
        }

        // Origin cell should be filtered by _minOriginDistanceSq or biome check.
        bool originHasLair = source.TryGetLair(0, 0, out Vector2 originAnchor);
        if (originHasLair)
        {
            Vector2.Distance(originAnchor, world.SpawnWorldPosition).Should().BeGreaterThanOrEqualTo(1800f);
        }

        int foundCount = 0;
        for (int cy = -4; cy <= 4; cy++)
        {
            for (int cx = -4; cx <= 4; cx++)
            {
                if (source.TryGetLair(cx, cy, out Vector2 anchor))
                {
                    foundCount++;
                    int tx = (int)MathF.Floor(anchor.X / world.TileSize);
                    int ty = (int)MathF.Floor(anchor.Y / world.TileSize);
                    expected.Should().Contain(world.Ground.PeekTile(tx, ty).Biome);
                }
            }
        }

        foundCount.Should().BeGreaterThan(0, "scanning 81 world cells with LairChance=1 should locate matching biome arenas");
    }

    [Fact]
    public void LandBossLairSource_WideActivationRing_PlacesNoLairNearerThanItsNearestDistance()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), 32f, 0.0008f);
        BossLairConfig crimson = CreatureTestData.LoadSpawning().LandBossLairs[0];
        BossLairConfig wide = new()
        {
            Monster = crimson.Monster,
            Biomes = crimson.Biomes,
            LairChance = 1f,
            ActivationRadius = 20_000f,
            RespawnTicks = crimson.RespawnTicks,
            IdleDespawnTicks = crimson.IdleDespawnTicks,
            CombatGraceTicks = crimson.CombatGraceTicks
        };
        float nearest = LandBossLairSource.NearestLairDistance(wide);
        LandBossLairSource source = new(world, wide);

        List<float> distances = [];
        for (int cy = -4; cy <= 3; cy++)
        {
            for (int cx = -4; cx <= 3; cx++)
            {
                if (source.TryGetLair(cx, cy, out Vector2 anchor))
                {
                    distances.Add(Vector2.Distance(anchor, world.SpawnWorldPosition));
                }
            }
        }

        nearest.Should().Be(28_000f, "a lair lies 1.4 activation radii out once that passes 1,800");
        distances.Should().NotBeEmpty().And.OnlyContain(distance => distance >= nearest);
    }

    [Fact]
    public void LandBossLairSource_ATreeOnTheLair_KeepsItThereOnceTheGroundIsLoaded_ButAStructureMovesIt()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), 32f, 0.0008f);
        BossLairConfig crimson = CreatureTestData.LoadSpawning().LandBossLairs[0];
        LandBossLairSource source = new(world, new BossLairConfig
        {
            Monster = crimson.Monster,
            Biomes = crimson.Biomes,
            LairChance = 1f,
            ActivationRadius = crimson.ActivationRadius,
        });
        (int cellX, int cellY, Vector2 unloaded, int tx, int ty) = FindALairUnderAProp(world, source);

        source.TryGetLair(cellX, cellY, out Vector2 loaded).Should().BeTrue();

        loaded.Should().Be(unloaded, "what the generator put there never stopped a boss");

        world.Buildings.ForcePlaceStructure(tx, ty, StructureKind.StoneWall);

        bool moved = !source.TryGetLair(cellX, cellY, out Vector2 built) || built != unloaded;
        moved.Should().BeTrue("a boss does not rise in what players build");
    }

    /// <summary>Finds a lair whose centre tile holds a natural solid prop, asked first while its ground is not loaded.</summary>
    private static (int CellX, int CellY, Vector2 Anchor, int TileX, int TileY) FindALairUnderAProp(ChunkWorld2D world, LandBossLairSource source)
    {
        for (int cy = -8; cy <= 8; cy++)
        {
            for (int cx = -8; cx <= 8; cx++)
            {
                if (!source.TryGetLair(cx, cy, out Vector2 anchor))
                {
                    continue;
                }

                int tx = (int)MathF.Floor(anchor.X / world.TileSize);
                int ty = (int)MathF.Floor(anchor.Y / world.TileSize);
                _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty));
                if (world.Props.HasSolidPropAt(tx, ty))
                {
                    return (cx, cy, anchor, tx, ty);
                }
            }
        }

        throw new InvalidOperationException("no lair of this world lies under a prop");
    }

    [Fact]
    public void AttackSystem_MultiProjectileFanPublishesAllShotsAndUtilityEvent()
    {
        AttackProfile[] profiles =
        [
            new AttackProfile
            {
                Kind = AttackKind.Projectile,
                MinRange = 0f,
                MaxRange = 250f,
                WindupTicks = 1,
                ActiveTicks = 1,
                RecoveryTicks = 1,
                CooldownTicks = 10,
                DamageMultiplier = 1f,
                ProjectileSpeed = 300f,
                ProjectileRadius = 6f,
                ProjectileCount = 3,
                SpreadDegrees = 30f,
                SelfHealFraction = 0.1f,
                SummonCount = 1,
                VisualVfxId = (byte)VfxClipId.FireInfernoLarge
            }
        ];

        RecordingEffects effects = new();
        AttackSystem system = new(profiles, effects);
        WorldSimulation world = new(tickRate: 30);
        world.RegisterSystem(system);

        Entity attacker = world.SpawnEntity(Vector2.Zero, 10f);
        world.Entities.SetHealth(attacker, new HealthComponent(50f, 100f));
        world.Entities.SetComponent(attacker, default(AttackStateComponent));

        AttackOrder order = new(0, Entity.Null, 10f, 1U, Accuracy: 1f) { Point = new Vector2(100f, 0f) };
        system.TryBeginAttack(world, attacker, in order, new FixedTickArgs(0, 1f / 30f, 0f)).Should().BeTrue();
        world.Tick(new FixedTickArgs(1, 1f / 30f, 1f / 30f));
        world.Tick(new FixedTickArgs(2, 1f / 30f, 2f / 30f));

        effects.ProjectilesLaunched.Should().Be(3);
        world.Events.Read<AttackUtilityEvent>().Length.Should().Be(1);
        AttackUtilityEvent util = world.Events.Read<AttackUtilityEvent>()[0];
        util.SelfHealFraction.Should().BeApproximately(0.1f, 0.0001f);
        util.SummonCount.Should().Be(1);
    }

    [Fact]
    public void ShippedMonsters_AllVisualVfxIdsAreDefinedAndBossesUseElementalClips()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        foreach (MonsterDefinition monster in catalog.Definitions)
        {
            foreach (AttackProfileDefinition atk in monster.Attacks)
            {
                if (atk.VisualVfxId != 0)
                {
                    Enum.IsDefined((VfxClipId)atk.VisualVfxId).Should().BeTrue(
                        $"{monster.Id} attack {atk.Kind} references unknown VisualVfxId={atk.VisualVfxId}");
                }
            }
        }

        catalog.TryGetIndex("crimson_overlord", out ushort overlordIdx).Should().BeTrue();
        catalog.GetDefinition(overlordIdx).Attacks[0].VisualVfxId.Should().Be((byte)VfxClipId.InfernoCataclysm);

        catalog.TryGetIndex("abyss_leviathan", out ushort leviathanIdx).Should().BeTrue();
        catalog.GetDefinition(leviathanIdx).Attacks[0].VisualVfxId.Should().Be((byte)VfxClipId.SkyLightningBolt);

        catalog.TryGetIndex("glacial_titan", out ushort titanIdx).Should().BeTrue();
        catalog.GetDefinition(titanIdx).Attacks[0].VisualVfxId.Should().Be((byte)VfxClipId.IceSphereBurst);

        catalog.TryGetIndex("slime_king", out ushort slimeKingIdx).Should().BeTrue();
        catalog.GetDefinition(slimeKingIdx).Attacks[1].VisualVfxId.Should().Be((byte)VfxClipId.AcidPool);
    }

    [Fact]
    public void MonsterFactory_HigherRanksIncreaseThreatSwitchMargin()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        catalog.TryGetIndex("wild_slime", out ushort slimeIdx).Should().BeTrue();
        WorldSimulation world = new(tickRate: 30);
        ScaledMonsterStats stats = new(Level: 5, BandIndex: 0, MaxHealth: 100f, Damage: 10f, Armor: 2f, MoveSpeed: 80f, IsNight: false);

        Entity normal = MonsterFactory.Spawn(world, catalog,
            new MonsterBirth(slimeIdx, Vector2.Zero, stats, MonsterLayer: 4U, TargetLayerMask: 2U) { Rank = MonsterRank.Normal });
        Entity mythic = MonsterFactory.Spawn(world, catalog,
            new MonsterBirth(slimeIdx, new Vector2(32f, 0f), stats, MonsterLayer: 4U, TargetLayerMask: 2U) { Rank = MonsterRank.Mythic });

        float normalMargin = world.Entities.GetComponent<Carbon.AI.Components.AiTacticsComponent>(normal).ThreatSwitchMargin;
        float mythicMargin = world.Entities.GetComponent<Carbon.AI.Components.AiTacticsComponent>(mythic).ThreatSwitchMargin;
        mythicMargin.Should().BeGreaterThan(normalMargin);
    }

    private sealed class RecordingEffects : IAttackEffects
    {
        public int ProjectilesLaunched { get; private set; }

        public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, System.Numerics.Vector2 origin, float damage) => true;

        public void LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request) =>
            this.ProjectilesLaunched++;
    }
}
