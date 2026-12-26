// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Creatures.Events;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Creatures.Tests;

public sealed class MonsterSpawnerTests(ITestOutputHelper output)
{
    // Measured on the cell spawner ADR-118 replaced, on this clock: everything that appears dies at once, one player
    // stands on one spot by day for an hour.
    private const int CellSpawnerKillsPerHour = 1845;

    private static Vector2 Frontier => SpawnRun.Frontier;

    [Fact]
    public void Update_PlayerAtWorldSpawn_NeverSpawnsInsideSafeZone()
    {
        SpawnRun run = new(seed: 11UL);
        _ = run.AddPlayer(new Vector2(900f, 0f));

        run.Step(900);

        run.Spawns.Should().NotBeEmpty();
        run.Spawns.Should().OnlyContain(s => s.Position.Length() >= run.Config.SafeZoneRadius);
    }

    [Fact]
    public void Update_PlayerEnters_FillsTheBudgetAtOnceFromTheFirstFillDistance()
    {
        SpawnRun run = new();
        _ = run.AddPlayer(Frontier);

        run.Step();

        run.Spawns.Count.Should().BeGreaterThanOrEqualTo(run.Config.PlayerBudget);
        run.Spawns.Should().OnlyContain(s => Vector2.Distance(s.Position, Frontier) >= run.Config.FirstFillMinDistance &&
            Vector2.Distance(s.Position, Frontier) <= run.Config.SpawnRadius);
        run.Spawns.Should().Contain(s => SpawnRun.InView(s.Position, Frontier, 832f), "the surroundings must not be empty on entry");
    }

    [Fact]
    public void Update_SameKeyAndHistory_GivesTheSameSpawns()
    {
        SpawnRun a = new(seed: 42UL);
        SpawnRun b = new(seed: 42UL);
        SpawnRun c = new(seed: 43UL);
        foreach (SpawnRun run in new[] { a, b, c })
        {
            _ = run.AddPlayer(Frontier);
            run.Step(1200);
        }

        a.Spawns.Should().NotBeEmpty();
        a.Spawns.Should().Equal(b.Spawns);
        c.Spawns.Should().NotEqual(a.Spawns);
    }

    [Fact]
    public void Update_LongRun_HoldsTheBudgetAndScalesLevelWithDistance()
    {
        SpawnRun run = new(seed: 5UL);
        _ = run.AddPlayer(Frontier);

        run.Step(9000);

        int within = run.CountWithin(Frontier, run.Config.SpawnRadius);
        within.Should().BeInRange(run.Config.PlayerBudget * 3 / 4, run.Config.PlayerBudget + run.Config.MaxPackExtra);
        foreach (MonsterSpawnedEvent spawn in run.Spawns)
        {
            int expected = run.Spawner.Scaling.Compute(spawn.Position.Length(), false, CreatureTestData.LoadCatalog().GetDefinition(spawn.MonsterIndex)).Level;
            spawn.Level.Should().Be(expected, "level follows distance from the world origin");
        }
    }

    [Fact]
    public void Update_LonePlayerByDay_MeetsADensityNearTheCellSpawners()
    {
        // Measured on the cell spawner ADR-118 replaced, on flat plains by day: 69 monsters within 1,792 units of a
        // standing player, and 6.8 in the 1,664-unit view of one walking. The new spawner stays within 25 % of the first.
        // The walk leads from level 17 to level 48, and the 6.8 was measured while the plains were empty above level 35;
        // with a species at every level (ADR-080) the same walk sees 9.4, and stays within 25 % of that.
        SpawnRun standing = new(seed: 1UL);
        _ = standing.AddPlayer(Frontier);
        standing.Step(9000);

        SpawnRun walking = new(seed: 1UL);
        Entity walker = walking.AddPlayer(Frontier);
        int seen = 0;
        const int Seconds = 600;
        for (int second = 0; second < Seconds + 60; second++)
        {
            walking.Move(walker, Frontier + new Vector2(0f, second * 120f));
            walking.Step(30);
            walking.Spawns.Clear();
            if (second >= 60)
            {
                Vector2 at = walking.PositionOf(walker);
                seen += walking.Monsters().Count(m => SpawnRun.InView(walking.PositionOf(m), at));
            }
        }

        standing.CountWithin(Frontier, 1792f).Should().BeInRange(52, 86);
        ((double)seen / Seconds).Should().BeInRange(7.1, 11.8);
    }

    [Fact]
    public void Update_Night_HoldsMoreStrongerMonstersAndMoreElites()
    {
        SpawnRun day = new(seed: 9UL);
        SpawnRun night = new(seed: 9UL, hour: 23f);
        _ = day.AddPlayer(Frontier);
        _ = night.AddPlayer(Frontier);

        day.Step(9000);
        night.Step(9000);

        night.Spawner.GetBudget().Should().Be(105);
        day.Spawner.GetBudget().Should().Be(70);
        night.CountWithin(Frontier, 1792f).Should().BeGreaterThan(day.CountWithin(Frontier, 1792f));
        night.Spawns.Should().OnlyContain(s => s.IsNight);
        night.Spawns.Count(s => s.IsElite).Should().BeGreaterThan(day.Spawns.Count(s => s.IsElite));
    }

    [Fact]
    public void Update_AfterTheFirstFill_NoMonsterAppearsInAnyPlayersView()
    {
        SpawnRun run = new(seed: 7UL);
        Entity walker = run.AddPlayer(Frontier);
        Entity other = run.AddPlayer(Frontier + new Vector2(1500f, 300f));
        run.Step();
        run.Spawns.Clear();

        int checkedSpawns = 0;
        for (int second = 0; second < 240; second++)
        {
            run.Move(walker, Frontier + new Vector2(second * 100f, 0f));
            run.Step(30);
            foreach (MonsterSpawnedEvent spawn in run.Spawns)
            {
                SpawnRun.InView(spawn.Position, run.PositionOf(walker)).Should().BeFalse($"second {second}");
                SpawnRun.InView(spawn.Position, run.PositionOf(other)).Should().BeFalse($"second {second}");
                checkedSpawns++;
            }

            run.Spawns.Clear();
        }

        checkedSpawns.Should().BeGreaterThan(100);
    }

    [Fact]
    public void Update_SixtyFifthPlayer_HasMonstersAroundThem()
    {
        SpawnRun run = new(seed: 3UL);
        Vector2 last = default;
        for (int i = 0; i < 65; i++)
        {
            last = Frontier + new Vector2(i % 13 * 2600f, i / 13 * 2600f);
            _ = run.AddPlayer(last);
        }

        run.Step(600);

        run.CountWithin(last, run.Config.SpawnRadius).Should().BeGreaterThan(run.Config.PlayerBudget / 2);
    }

    [Fact]
    public void Update_TenPlayersTogether_MeetMoreThanOneAlone_AtMostThreeTimes()
    {
        SpawnRun alone = new(seed: 4UL);
        SpawnRun party = new(seed: 4UL);
        _ = alone.AddPlayer(Frontier);
        for (int i = 0; i < 10; i++)
        {
            _ = party.AddPlayer(Frontier + new Vector2(i * 20f, 0f));
        }

        alone.Step(3000);
        party.Step(3000);

        int one = alone.CountWithin(Frontier, 1792f);
        int ten = party.CountWithin(Frontier, 1792f);
        ten.Should().BeGreaterThan(one * 3 / 2);
        // Each player's circle is its own, so the slivers at the edges hold a few more than three budgets; uncapped, ten
        // players would ask for five and a half.
        ten.Should().BeLessThanOrEqualTo(alone.Config.PlayerBudget * 7 / 2);
    }

    [Fact]
    public void Update_EmptyArea_FillsToHalfInAboutTenSeconds()
    {
        SpawnRun run = new(seed: 6UL);
        Entity player = run.AddPlayer(Frontier);
        run.Step();
        Vector2 fresh = Frontier + new Vector2(30_000f, 0f);
        run.Move(player, fresh);

        run.Step(300);

        run.CountWithin(fresh, run.Config.SpawnRadius).Should().BeInRange(28, 46, "half of the budget of 70, give or take packs and chance");
    }

    [Fact]
    public void Update_KillingWithoutPauseOnOneSpot_YieldsNoMoreKillsAnHourThanTheCellSpawner()
    {
        int surface = KillsPerHour(CreatureTestData.LoadSpawning(), BiomeKind.LushPlains);
        int caverns = KillsPerHour(CreatureTestData.LoadSpawning().ForDungeon(), BiomeKind.Cavern);
        output.WriteLine($"kills an hour: surface {surface}, caverns {caverns}");

        surface.Should().BeLessThanOrEqualTo(CellSpawnerKillsPerHour);
        surface.Should().BeGreaterThan(CellSpawnerKillsPerHour / 2, "standing and fighting still pays");
        caverns.Should().BeLessThan(surface / 2, "caverns stay clearly slower than the surface");
    }

    [Fact]
    public void Update_LitGround_HoldsNoSpawn_AndSpawnsAgainWhenTheTorchesAreGone()
    {
        const float TileSize = 32f;
        ChunkWorld2D chunks = new(new ProceduralWorldGenerator(42UL), TileSize);
        ChunkWorldSpawnSurface surface = new(chunks, villageSafeMarginTiles: 0);
        int centre = 4100;
        Vector2 at = new((centre + 0.5f) * TileSize, (centre + 0.5f) * TileSize);
        chunks.UpdateAroundPosition(at, chunkRadius: 3, evictionRadius: 8);
        List<(int X, int Y)> torches = [];
        for (int x = centre - 70; x <= centre + 70; x += 10)
        {
            for (int y = centre - 70; y <= centre + 70; y += 10)
            {
                chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.StandingTorch);
                torches.Add((x, y));
            }
        }

        SpawnRun lit = new(seed: 8UL, surface: surface);
        _ = lit.AddPlayer(at);
        lit.Step(300);
        lit.Spawns.Should().BeEmpty("every tile of the spawn radius is lit");

        foreach ((int x, int y) in torches)
        {
            chunks.Buildings.TryDemolishStructure(x, y).Should().BeTrue();
        }

        lit.Step(300);
        lit.Spawns.Should().NotBeEmpty("the ground is dark again");
    }

    [Fact]
    public void Update_Dawn_NightSpeciesLeaveUnseen_ButNotWhileInView()
    {
        SpawnRun run = new(seed: 12UL, config: NightArcherConfig(), hour: 23f);
        _ = run.AddPlayer(Frontier);
        run.Step(600);
        List<Entity> archers = [.. run.Monsters().Where(m => !SpawnRun.InView(run.PositionOf(m), Frontier))];
        archers.Count.Should().BeGreaterThan(3);
        Entity watched = archers[0];
        run.Move(watched, Frontier + new Vector2(500f, 0f));

        run.Spawner.TimeOfDayHours = 6f;
        run.Spawns.Clear();
        run.Step(30);

        run.World.Entities.IsAlive(watched).Should().BeTrue("nobody sees a monster vanish");
        archers.Skip(1).Should().OnlyContain(m => !run.World.Entities.IsAlive(m));
        run.Spawns.Should().BeEmpty("night species do not spawn by day");
    }

    [Fact]
    public void Update_FarFromEveryPlayer_IdleLeavesButFightingAndHurtStay()
    {
        SpawnRun run = new(seed: 13UL);
        Entity player = run.AddPlayer(Frontier);
        run.Step(30);
        List<Entity> monsters = run.Monsters();
        Entity chasing = monsters[0];
        Entity hurt = monsters[1];
        Entity idle = monsters[2];
        ref AiBrainComponent brain = ref run.World.Entities.GetComponent<AiBrainComponent>(chasing);
        brain = brain with { State = AiState.Chase };
        HealthComponent health = run.World.Entities.GetHealth(hurt);
        run.World.Entities.SetHealth(hurt, new HealthComponent(health.Current - 1f, health.Max));
        run.Step(30);

        run.Move(player, Frontier + new Vector2(50_000f, 0f));
        run.Step(15);

        run.World.Entities.IsAlive(idle).Should().BeFalse("far beyond the far distance it leaves at once");
        run.World.Entities.IsAlive(chasing).Should().BeTrue("a fighting monster never vanishes");
        run.World.Entities.IsAlive(hurt).Should().BeTrue("damaged within the last 20 s");

        run.Step(700);
        run.World.Entities.IsAlive(hurt).Should().BeFalse();
        run.World.Entities.IsAlive(chasing).Should().BeTrue();
    }

    // The scan goes by positions it kept for a few seconds, and must look again before it removes anything.
    [Fact]
    public void Update_AMonsterThatCameIntoViewSinceItWasLastRead_DoesNotVanish()
    {
        SpawnRun run = new(seed: 17UL);
        Entity player = run.AddPlayer(Frontier);
        run.Step(30);
        List<Entity> monsters = run.Monsters();
        Vector2 elsewhere = Frontier + new Vector2(50_000f, 0f);
        foreach (Entity monster in monsters)
        {
            run.Move(monster, elsewhere + new Vector2(100f, 0f));
        }

        run.Move(player, elsewhere);
        run.Step(15);

        monsters.Should().OnlyContain(m => run.World.Entities.IsAlive(m), "all of them stand in view now");
    }

    [Fact]
    public void Update_BetweenTheTwoDistances_IdleMonstersLeaveAtRandom()
    {
        SpawnRun run = new(seed: 14UL);
        Entity player = run.AddPlayer(Frontier);
        run.Step();
        List<Entity> monsters = run.Monsters();
        foreach (Entity monster in monsters)
        {
            run.Move(monster, Frontier + new Vector2(1900f, 0f));
        }

        run.Move(player, Frontier);
        run.Step(900);

        int left = monsters.Count(m => !run.World.Entities.IsAlive(m));
        left.Should().BeInRange(monsters.Count * 2 / 5, monsters.Count * 17 / 20, "about 63 % leave within one mean stay of 30 s");
    }

    [Fact]
    public void Update_PlayerWalksTwoThousandTiles_LeavesNothingBehind()
    {
        SpawnRun run = new(seed: 15UL);
        Entity player = run.AddPlayer(Frontier);
        for (int step = 0; step <= 640; step++)
        {
            run.Move(player, Frontier + new Vector2(step * 100f, 0f));
            run.Step(30);
            run.Spawns.Clear();
        }

        Vector2 end = run.PositionOf(player);
        run.Spawner.LiveMonsterCount.Should().BeLessThanOrEqualTo(run.Config.PlayerBudget * 2);
        run.Monsters().Should().HaveCount(run.Spawner.LiveMonsterCount)
            .And.OnlyContain(m => Vector2.Distance(run.PositionOf(m), end) <= run.Config.DespawnFarDistance);

        run.World.DespawnEntity(player);
        run.Step(30);
        run.Spawner.PlayerStateCount.Should().Be(0);
        run.Spawner.LiveMonsterCount.Should().Be(0);
    }

    [Fact]
    public void Update_ScanWithAHundredPlayers_AllocatesNothing()
    {
        SpawnRun run = new(seed: 16UL);
        for (int i = 0; i < 100; i++)
        {
            _ = run.AddPlayer(Frontier + new Vector2(i % 10 * 1500f, i / 10 * 1500f));
        }

        run.Step(3000);
        ulong tick = 3000UL;

        AllocationResult result = AllocationProbe.Measure(100, warmupIterations: 2000, _ =>
        {
            tick += 15UL;
            run.Spawner.RequestScan();
            run.Spawner.Update(run.World, new Carbon.Simulation.Clock.FixedTickArgs(tick, 1f / 30f, tick / 30.0));
            run.World.Events.ClearAll();
            run.World.ClearAllDirtyFlags();
        });

        run.Spawner.LiveMonsterCount.Should().BeGreaterThan(1000);
        result.Bytes.Should().Be(0, result.ToString());
    }

    [Fact]
    public void Update_NoBudget_PlacesNoWanderingMonster()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        config = config with { PlayerBudget = 0 };
        SpawnRun run = new(config: config);
        _ = run.AddPlayer(Frontier);

        run.Step(600);

        run.Spawns.Should().BeEmpty();
    }

    [Fact]
    public void Update_StandingPlayer_HasNoRingOfMonstersJustOffScreen()
    {
        SpawnRun run = new(seed: 21UL);
        _ = run.AddPlayer(Frontier);
        run.Step();
        int first = run.Monsters().Count;

        run.Step(30 * 60 * 5);

        run.Spawns.Should().HaveCountLessThanOrEqualTo(first + 5, "nothing within the spawn radius leaves, so nothing is placed again");
    }

    [Fact]
    public void Update_AreaClearedAtOnce_GetsItsFirstReplacementsWithinSeconds()
    {
        SpawnRun run = new(seed: 22UL);
        _ = run.AddPlayer(Frontier);
        run.Step(30);
        ClearAll(run);

        run.Step(150);

        run.Monsters().Count.Should().BeInRange(5, run.Config.RefillBurst + run.Config.MaxPackExtra + 3);
    }

    [Fact]
    public void Update_WaitingAndThenKillingAllAgain_BringsNoMoreThanTheLimit()
    {
        SpawnRun run = new(seed: 23UL);
        _ = run.AddPlayer(Frontier);
        run.Step(30);
        ClearAll(run);
        const int Minutes = 10;
        run.Step(30 * 60 * Minutes);
        ClearAll(run);
        run.Spawns.Clear();

        run.Step(30 * 60);

        int limit = run.Config.RefillBurst + (int)run.Config.RefillPerMinute + run.Config.MaxPackExtra;
        run.Spawns.Should().HaveCountLessThanOrEqualTo(limit);
    }

    [Fact]
    public void Update_LeavingTheGroundAndComingBack_DoesNotRefillItAtOnce()
    {
        SpawnRun run = new(seed: 24UL);
        Entity player = run.AddPlayer(Frontier);
        run.Step(30);
        ClearAll(run);
        run.Step((int)run.Config.ScanIntervalTicks); // a scan sees the kills
        run.World.DespawnEntity(player);
        run.Step(30);
        run.Spawner.DepartedDebtCount.Should().Be(1);
        run.Spawns.Clear();

        _ = run.AddPlayer(Frontier);
        run.Step(2);

        run.Spawns.Should().HaveCountLessThanOrEqualTo(run.Config.RefillBurst + 8, "the debt is handed to whoever stands there next");
        run.Step(30 * 60 * 6);
        run.Spawner.DepartedDebtCount.Should().Be(0);
    }

    [Fact]
    public void Update_MonstersBeyondNotice_Rest_AndWakeAsThePlayerComesNear()
    {
        SpawnRun run = new(seed: 25UL);
        Entity player = run.AddPlayer(Frontier);
        run.Step(300);
        List<Entity> resting = run.Monsters().FindAll(run.World.Entities.HasComponent<Dormant>);
        resting.Should().NotBeEmpty();
        resting.Should().OnlyContain(m => !SpawnRun.InView(run.PositionOf(m), Frontier, 832f + 192f));

        run.Move(player, run.PositionOf(resting[0]));
        run.Step(run.Config.ScanIntervalTicks > 0 ? (int)run.Config.ScanIntervalTicks : 1);

        run.World.Entities.HasComponent<Dormant>(resting[0]).Should().BeFalse();
    }

    [Fact]
    public void Update_RestingMonsterThatIsDamaged_Wakes()
    {
        SpawnRun run = new(seed: 27UL);
        _ = run.AddPlayer(Frontier);
        run.Step(300);
        Entity resting = run.Monsters().Find(run.World.Entities.HasComponent<Dormant>);
        float max = run.World.Entities.GetHealth(resting).Max;

        run.World.Entities.SetHealth(resting, new HealthComponent(max - 1f, max));
        run.Step((int)run.Config.ScanIntervalTicks * 9);

        run.World.Entities.HasComponent<Dormant>(resting).Should().BeFalse();
    }

    [Theory]
    [InlineData(800f, 2400f, "*spawnRadius*")]
    [InlineData(1792f, 1500f, "*despawnFarDistance*")]
    public void Validate_DistancesThatCannotWork_AreRefused(float spawnRadius, float despawnFar, string message)
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        config = config with { SpawnRadius = spawnRadius, DespawnNearDistance = 1000f, DespawnFarDistance = despawnFar };

        config.Invoking(SpawningCompiler.Judge).Should().Throw<InvalidDataException>().WithMessage(message);
    }

    [Fact]
    public void Update_WorldTotal_IsSharedEvenly_HoweverLateAPlayerArrives()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        config = config with { WorldBudget = 90 };
        SpawnRun run = new(seed: 26UL, config: config);
        Vector2[] places = [Frontier, Frontier + new Vector2(10_000f, 0f), Frontier + new Vector2(0f, 10_000f)];
        _ = run.AddPlayer(places[0]);
        run.Step(900);
        _ = run.AddPlayer(places[1]);
        _ = run.AddPlayer(places[2]);

        run.Step(30 * 60 * 6);

        foreach (Vector2 place in places)
        {
            run.CountWithin(place, config.SpawnRadius).Should().BeInRange(20, 40, "90 shared by three, whoever came first");
        }
    }

    private static void ClearAll(SpawnRun run)
    {
        foreach (Entity monster in run.Monsters())
        {
            run.Kill(monster);
        }
    }

    private static int KillsPerHour(SpawningConfig config, BiomeKind biome)
    {
        SpawnRun run = new(seed: 1UL, config: config, surface: new FixedBiomeSampler(biome));
        _ = run.AddPlayer(Frontier);
        int kills = 0;
        for (int i = 0; i < 3600 * 2; i++)
        {
            run.Step(15);
            foreach (MonsterSpawnedEvent spawn in run.Spawns)
            {
                if (run.World.Entities.IsAlive(spawn.Monster))
                {
                    run.Kill(spawn.Monster);
                    kills++;
                }
            }

            run.Spawns.Clear();
        }

        return kills;
    }

    private static SpawningConfig NightArcherConfig()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        config.SpawnTables =
        [
            new SpawnTable
            {
                Biome = BiomeKind.LushPlains,
                Entries = [new SpawnTableEntry { Monster = "skeleton_archer", Weight = 0f, NightWeight = 100f }],
            },
        ];
        return config;
    }
}
