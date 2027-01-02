// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Creatures.Bounties;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Creatures.Systems;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>The keeper of the Root Fire (ADR-227 D10): attacks that can be read, and lairs that cost the tick no search.</summary>
public sealed class RootFireKeeperTests
{
    private const string Keeper = "root_fire_keeper";
    private const ulong Seed = 1337UL;
    private const float HeroRadius = 10f;

    // What a player takes to see a telegraph and start to move.
    private const int ReactionTicks = 8;

    [Fact]
    public void BountyPools_TheKeeper_IsNamedOnlyByTheHighestRank()
    {
        BountyPools pools = BountyPools.From(CreatureTestData.LoadCatalog(), CreatureTestData.LoadSpawning());

        pools.For(BountyTier.Mythic).Should().Contain(RootFireKeeper.ArchetypeId);
        pools.For(BountyTier.Mythril).Should().NotContain(RootFireKeeper.ArchetypeId);
    }

    [Fact]
    public void Keeper_Yard_IsLeftByNeitherItsEyesNorItsChase()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        MonsterDefinition keeper = catalog.GetDefinition(catalog.GetIndex("root_fire_keeper"));
        const float Yard = RootFireKeeper.YardTiles * 32f;

        keeper.LeashRange.Should().Be(Yard, "the temple round a lair is built about the yard");
        keeper.AggroRange.Should().BeLessThan(Yard, "who passes along a way at the edge does not wake it");
        keeper.Attacks.ToArray().Max(static attack => attack.AreaRadius).Should().BeLessThan(Yard, "there is room to step out of every blow");
    }

    [Fact]
    public void Keeper_Attacks_GrowWithItsPhasesAndOneLeavesTheGroundBurning()
    {
        MonsterDefinition keeper = Definition();

        keeper.IsBoss.Should().BeTrue();
        keeper.Attacks.Where(a => a.MaxHpFraction == 0f).Should().HaveCount(3, "three from the first blow");
        keeper.Attacks.Should().ContainSingle(a => a.MaxHpFraction == BossPhase.SecondPhaseFraction);
        keeper.Attacks.Should().ContainSingle(a => a.MaxHpFraction == BossEnrage.HealthFraction);
        keeper.Attacks.Where(a => a.LingerTicks > 0).Should().HaveCount(2).And.OnlyContain(a => a.Kind == AttackKind.Spell);
    }

    [Fact]
    public void Keeper_EveryAttack_MissesWhoWalksOffWhenItIsTold()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        catalog.TryGetIndex(Keeper, out ushort index).Should().BeTrue();
        catalog.GetAttackProfileRange(index, out ushort first, out int count);
        count.Should().Be(5);

        for (int p = 0; p < count; p++)
        {
            AttackProfile profile = catalog.AttackProfiles[first + p];

            new Duel(profile).Run(walks: false).Should().BeTrue("attack #{0} reaches who stands still", p);
            new Duel(profile).Run(walks: true).Should().BeFalse("attack #{0} can be walked out of", p);
        }
    }

    [Fact]
    public void Lairs_AreNotKnownBeforeTheBackgroundHasWorkedThemOut()
    {
        UnderworldWorldGenerator generator = new(Seed);
        UnderworldBossLairSource source = new(new ChunkWorld2D(generator, 32f), generator.Lairs);

        source.IsKnown(0, 0).Should().BeFalse("asking works nothing out");
        source.Prepare(0, 0);
        SpinWait.SpinUntil(() => source.IsKnown(0, 0), TimeSpan.FromSeconds(30)).Should().BeTrue("a worker finds it");

        generator.Lairs.TryGet(0, 0, out (int TileX, int TileY) tile).Should().BeTrue();
        source.TryGetLair(0, 0, out Vector2 anchor).Should().BeTrue();
        anchor.Should().Be(new Vector2((tile.TileX + 0.5f) * 32f, (tile.TileY + 0.5f) * 32f));
        AllocationProbe.Measure(64, warmupIterations: 16, _ => source.TryGetLair(0, 0, out Vector2 _)).Bytes.Should().Be(0);
    }

    [Fact]
    public void Scan_OfACellNotKnownYet_AsksForItAndLooksNothingUp()
    {
        SlowLairs lairs = new();
        KeeperArena arena = new(lairs);
        arena.Hero(new Vector2(600f, 600f));

        arena.Step(arena.Config.ScanIntervalTicks * 3);

        lairs.Lookups.Should().Be(0);
        lairs.Prepared.Should().Contain((0, 0));
        arena.Keeper.Should().Be(Entity.Null);

        lairs.Known = true;
        arena.Step(arena.Config.ScanIntervalTicks);

        arena.Keeper.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Rise_UnderTheMines_IsTenLevelsAboveTheSurfaceAtTheSameTile()
    {
        SlowLairs lairs = new() { Known = true };
        KeeperArena arena = new(lairs);
        arena.Hero(new Vector2(600f, 600f));

        arena.Step(arena.Config.ScanIntervalTicks);

        int surface = new MonsterScaling(CreatureTestData.LoadSpawning()).LevelAt(SlowLairs.Anchor.Length(), out _);
        arena.World.Entities.GetComponent<MonsterComponent>(arena.Keeper).Level.Should().Be((byte)(surface + 10));
    }

    [Fact]
    public void Underworld_RaisesItsKeeperAndNoOtherLandLair()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning().ForUnderworld();

        config.Underworld!.BossLair!.Monster.Should().Be(Keeper);
        config.LandBossLairs.Should().BeEmpty();
        config.BossLairs.Should().BeNull();
    }

    [Fact]
    public void Keeper_WalksInLava_SoNoLakeShieldsAHeroFromIt() => Definition().WalksInLava.Should().BeTrue();

    private static MonsterDefinition Definition()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        catalog.TryGetIndex(Keeper, out ushort index).Should().BeTrue();
        return catalog.GetDefinition(index);
    }

    /// <summary>One attack of the keeper against a hero who stands at the worst place for it.</summary>
    private sealed class Duel : IAttackEffects
    {
        private const float Dt = 1f / 30f;
        private const uint HeroLayer = 2;

        private readonly AttackProfile _profile;
        private bool _hit;

        public Duel(AttackProfile profile) => _profile = profile;

        public bool Run(bool walks)
        {
            WorldSimulation world = new(tickRate: 30);
            AttackSystem attacks = new([_profile], this);
            world.RegisterSystem(attacks);
            Entity keeper = world.SpawnEntity(Vector2.Zero, radius: 28f);
            world.Entities.SetVelocity(keeper, new Velocity2D(Vector2.Zero));

            // In the middle of a circle laid on the hero; else close before the keeper, halfway into its reach.
            bool laid = _profile.Kind == AttackKind.Spell;
            Vector2 start = new(laid ? 200f : MathF.Max(28f + HeroRadius, _profile.AreaRadius * 0.4f), 0f);
            Entity hero = world.SpawnEntity(start, radius: HeroRadius);
            world.Entities.SetCollider(hero, Collider2D.CreateCircle(HeroRadius) with { Layer = HeroLayer });

            AttackOrder order = new(0, hero, 10f, HeroLayer, Accuracy: 1f);
            attacks.TryBeginAttack(world, keeper, in order, new FixedTickArgs(0, Dt, 0)).Should().BeTrue();

            // Out of a circle by any side, out of a sweep by its nearer edge, and out of a slam straight away.
            Vector2 away = _profile.StrikesAllRound || _profile.Kind == AttackKind.Spell ? Vector2.UnitX : Vector2.UnitY;
            uint strikes = _profile.WindupTicks + _profile.TravelTicks + _profile.ActiveTicks;
            for (uint tick = 1; tick <= strikes; tick++)
            {
                if (walks && tick > ReactionTicks)
                {
                    Vector2 at = world.Entities.GetTransform(hero).Position;
                    world.Entities.SetTransform(hero, new Transform2D(at + (away * (MovementSystem.BaseWalkSpeed * Dt))));
                }

                world.Events.ClearAll();
                world.Tick(new FixedTickArgs(tick, Dt, tick * Dt));
            }

            return _hit;
        }

        public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage)
        {
            _hit = true;
            return true;
        }

        public void LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
        {
        }
    }

    /// <summary>One lair, known only once the test says so.</summary>
    private sealed class SlowLairs : ILairSource
    {
        public static readonly Vector2 Anchor = new(1000f, 1000f);

        public bool Known { get; set; }

        public int Lookups { get; private set; }

        public HashSet<(int X, int Y)> Prepared { get; } = [];

        public float CellSize => 40_960f;

        public float ChunkSize => 1_024f;

        public bool IsKnown(int cellX, int cellY) => this.Known;

        public void Prepare(int cellX, int cellY) => this.Prepared.Add((cellX, cellY));

        public bool TryGetLair(int cellX, int cellY, out Vector2 anchor)
        {
            this.Lookups++;
            anchor = Anchor;
            return cellX == 0 && cellY == 0;
        }
    }

    private sealed class KeeperArena
    {
        private readonly BossLairSystem _system;
        private ulong _tick;

        public KeeperArena(ILairSource lairs)
        {
            this.World = new WorldSimulation(tickRate: 30);
            _system = new BossLairSystem(
                CreatureTestData.LoadCatalog(), this.Config, this.Config.Underworld!.BossLair!, new MonsterScaling(this.Config),
                lairs, Vector2.Zero);
            this.World.RegisterSystem(_system);
        }

        public SpawningConfig Config { get; } = CreatureTestData.LoadSpawning().ForUnderworld();

        public WorldSimulation World { get; }

        public Entity Keeper => _system.GetBoss(0, 0);

        public void Hero(Vector2 at)
        {
            Entity hero = this.World.SpawnEntity(at, radius: HeroRadius);
            this.World.Entities.SetComponent(hero, default(SpawnAnchorComponent));
        }

        public void Step(uint ticks)
        {
            for (uint i = 0; i < ticks; i++)
            {
                this.World.Events.ClearAll();
                this.World.Tick(new FixedTickArgs(_tick, 1f / 30f, _tick / 30.0));
                _tick++;
            }
        }
    }
}
