// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Application.World.Shrines;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Props;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Praying at an ancient shrine (ADR-126).</summary>
public sealed class ShrineWorldTests
{
    private const ulong Conn = 127UL;
    private const int PrayerTicks = 2 * 30;

    [Fact]
    public void Pray_GivesTheBlessingOfTheBiomeOnlyAfterTwoSeconds()
    {
        Fixture f = new();

        f.Pray().Should().Be(OpStatus.Ok);
        f.Step(PrayerTicks - 2);

        f.Blessings().Should().BeEmpty();

        f.Step(4);

        f.Blessings().Should().Equal(f.ExpectedBlessing);
        f.Hero.Shrines.Should().Be(new CharacterShrines(f.Today, f.ShrineKey));
        f.Sink.ShrineStatuses.Select(s => s.Phase).Should().ContainInOrder(ShrinePhase.Praying, ShrinePhase.Blessed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pray_BrokenByMovingOrBeingHurt_GivesNothingAndCostsNothing(bool move)
    {
        Fixture f = new();
        f.Pray().Should().Be(OpStatus.Ok);
        f.Step(10);

        if (move)
        {
            ref Transform2D transform = ref f.World.Simulation.Entities.GetTransform(f.Hero.Entity);
            transform = transform with { Position = transform.Position + new Vector2(12f, 0f) };
        }
        else
        {
            f.World.Simulation.Entities.SetHealth(f.Hero.Entity, new HealthComponent(50f, 100f));
        }

        f.Step(PrayerTicks);

        f.Blessings().Should().BeEmpty();
        f.Hero.Shrines.Tiles.Should().BeNull();
        f.Sink.ShrineStatuses.Select(s => s.Phase).Should().Contain(ShrinePhase.Interrupted);
    }

    [Fact]
    public void Pray_InADuel_IsRefused()
    {
        Fixture f = new();
        f.EnterADuel();

        f.Pray().Should().Be(OpStatus.Forbidden);
        f.Step(PrayerTicks + 2);

        f.Blessings().Should().BeEmpty();
        f.Hero.Shrines.Tiles.Should().BeNull();
    }

    [Fact]
    public void Pray_WhenADuelIsAccepted_EndsWithoutCost()
    {
        Fixture f = new();
        f.Pray().Should().Be(OpStatus.Ok);
        f.Step(10);

        f.EnterADuel();
        f.Step(PrayerTicks);

        f.Blessings().Should().BeEmpty();
        f.Hero.Shrines.Tiles.Should().BeNull();
        f.Sink.ShrineStatuses.Select(s => s.Phase).Should().Contain(ShrinePhase.Interrupted);
    }

    [Fact]
    public void Pray_HitAfterAHeal_IsStillBroken_ThoughHealthIsAboveWhereItStarted()
    {
        Fixture f = new();
        f.World.Simulation.Entities.SetHealth(f.Hero.Entity, new HealthComponent(50f, 100f));
        f.Pray().Should().Be(OpStatus.Ok);
        f.Step(5);
        f.World.Simulation.Entities.SetHealth(f.Hero.Entity, new HealthComponent(80f, 100f));
        f.Step(5);
        f.World.Simulation.Entities.SetHealth(f.Hero.Entity, new HealthComponent(70f, 100f));

        f.Step(PrayerTicks);

        f.Blessings().Should().BeEmpty();
        f.Sink.ShrineStatuses.Select(s => s.Phase).Should().Contain(ShrinePhase.Interrupted);
    }

    [Fact]
    public void ResumingALingeringCharacter_TellsTheNewClientWhichShrinesAreSpent()
    {
        Fixture f = new();
        f.Pray().Should().Be(OpStatus.Ok);
        f.Step(PrayerTicks + 2);
        CharacterRecord record = f.Hero.SourceCharacter;
        f.Hero.LastCombatDamageTick = f.World.CurrentTick;
        f.World.LeaveWorld(Conn).Should().BeTrue();

        f.World.TryEnterWorld(5_000UL, record).Status.Should().Be(OpStatus.Ok);
        f.Step(1);

        f.Sink.ShrineStatuses.Where(s => s.ConnectionId == 5_000UL && s.Phase == ShrinePhase.Snapshot)
            .Should().ContainSingle().Which.Used.Select(static t => t.TileX).Should().Equal(f.ShrineX);
    }

    [Fact]
    public void Pray_AtTheSameShrine_IsRefusedUntilTheNextUtcDay()
    {
        Fixture f = new();
        f.Pray().Should().Be(OpStatus.Ok);
        f.Step(PrayerTicks + 2);

        f.Pray().Should().Be(OpStatus.Conflict);

        f.Time.Advance(TimeSpan.FromDays(1));
        f.Pray().Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void WhenTheDayTurns_ThePlayerIsSentTheEmptyListOnce()
    {
        Fixture f = new();
        f.Pray().Should().Be(OpStatus.Ok);
        f.Step(PrayerTicks + 2);
        f.Sink.ShrineStatuses.Clear();

        f.Time.Advance(TimeSpan.FromDays(1));
        f.Step(3);

        (ulong connectionId, ShrinePhase phase, ShrineTileWire[] used) = f.Sink.ShrineStatuses.Should().ContainSingle().Subject;
        connectionId.Should().Be(Conn);
        phase.Should().Be(ShrinePhase.Snapshot);
        used.Should().BeEmpty();
    }

    [Fact]
    public void Pray_AfterThreeShrinesToday_IsRefused_ButNotAfterThreeOfYesterday()
    {
        Fixture f = new();
        f.Hero.Shrines = new CharacterShrines(f.Today, "1,1;2,2;3,3");

        f.Pray().Should().Be(OpStatus.RateLimited);

        f.Hero.Shrines = new CharacterShrines(f.Today - 1, "1,1;2,2;3,3");
        f.Pray().Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void Blessing_ReplacesTheOtherOne()
    {
        Fixture f = new();
        string other = ShrineBlessings.All.First(key => key != f.ExpectedBlessing);
        f.World.StatusRules.Apply(f.Hero.Entity, other, StatusSource.None).Should().BeTrue();

        f.Pray().Should().Be(OpStatus.Ok);
        f.Step(PrayerTicks + 2);

        f.Blessings().Should().Equal(f.ExpectedBlessing);
    }

    [Fact]
    public void Pray_WhereNoShrineStands_IsNotFound()
    {
        Fixture f = new();

        f.World.TryPray(Conn, f.ShrineX + 1, f.ShrineY).Should().Be(OpStatus.NotFound);
    }

    [Fact]
    public void Blessings_FollowTheBiomeGroups()
    {
        ShrineBlessings.ForBiome(BiomeKind.AncientForest).Should().Be("shrine_bounty");
        ShrineBlessings.ForBiome(BiomeKind.BlossomWoods).Should().Be("shrine_bounty");
        ShrineBlessings.ForBiome(BiomeKind.LushPlains).Should().Be("shrine_stride");
        ShrineBlessings.ForBiome(BiomeKind.Savanna).Should().Be("shrine_stride");
        ShrineBlessings.ForBiome(BiomeKind.FrozenTundra).Should().Be("shrine_vigor");
        ShrineBlessings.ForBiome(BiomeKind.AlpinePeaks).Should().Be("shrine_vigor");
        ShrineBlessings.ForBiome(BiomeKind.MistySwamp).Should().Be("shrine_sight");
        ShrineBlessings.ForBiome(BiomeKind.Cavern).Should().Be("shrine_sight");
    }

    [Fact]
    public void Bounty_RaisesTheHarvestYieldByFifteenPercent()
    {
        Fixture f = new();
        HarvestYield(f).Should().Be(1f);

        f.World.StatusRules.Apply(f.Hero.Entity, "shrine_bounty", StatusSource.None).Should().BeTrue();

        HarvestYield(f).Should().BeApproximately(1.15f, 0.0001f);
    }

    private static float HarvestYield(Fixture f)
    {
        f.World.StatusRules.TryGetBuffer(f.Hero.Entity, out StatusEffectBuffer buffer).Should().BeTrue();
        return buffer.HarvestYieldMultiplier(f.World.StatusRules.Catalog);
    }

    private sealed class Fixture
    {
        public Fixture()
        {
            this.Sink = new RecordingOutboundSink();
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                WorldId = "skyhaven",
                WorldKind = WorldKind.TownHub,
                GeneratorKind = "skyhaven",
                Creatures = TestCreatures.WithoutWanderers(),
                Entropy = TestGameplayEntropy.Create(127UL),
                Time = this.Time,
            });
            (this.ShrineX, this.ShrineY) = FindShrine(this.World);

            Vector2 beside = new((this.ShrineX + 0.5f) * 32f, (this.ShrineY + 1.5f) * 32f);
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), "Pilgrim", 100UL, default, beside.X, beside.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
                DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted, WorldId: "skyhaven");
            this.World.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
            ref Transform2D transform = ref this.World.Simulation.Entities.GetTransform(this.Hero.Entity);
            transform = transform with { Position = beside };
            this.Step(1);
            transform = ref this.World.Simulation.Entities.GetTransform(this.Hero.Entity);
            transform = transform with { Position = beside };
        }

        public AuthoritativeWorld World { get; }

        public RecordingOutboundSink Sink { get; }

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));

        public int ShrineX { get; }

        public int ShrineY { get; }

        public string ShrineKey => FormattableString.Invariant($"{this.ShrineX},{this.ShrineY}");

        public int Today => (int)(this.Time.GetUtcNow().ToUnixTimeSeconds() / 86_400L);

        public string ExpectedBlessing => ShrineBlessings.ForBiome(this.World.Chunks.Chunks.LoadTile(this.ShrineX, this.ShrineY).Biome);

        public PlayerState Hero
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        /// <summary>The state an accepted duel leaves the player in, from its countdown on.</summary>
        public void EnterADuel() => this.Hero.Bout = new DuelFighter(new ActiveDuel(1U, Conn, Conn + 1UL, 0UL, FixedTickClock.WorldTickRate), this.Hero, this.Hero);

        public OpStatus Pray() => this.World.TryPray(Conn, this.ShrineX, this.ShrineY);

        public string[] Blessings() => [.. ShrineBlessings.All.Where(key => this.World.StatusRules.HasActiveKey(this.Hero.Entity, key))];

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        private static (int X, int Y) FindShrine(AuthoritativeWorld world)
        {
            for (int chunkY = -4; chunkY <= 4; chunkY++)
            {
                for (int chunkX = -4; chunkX <= 4; chunkX++)
                {
                    foreach (MapProp prop in world.Chunks.Chunks.GetOrCreate(chunkX, chunkY).Props)
                    {
                        if (prop.Type == MapPropKind.AncientShrine)
                        {
                            int x = (int)MathF.Floor(prop.WorldPositionX / 32f);
                            int y = (int)MathF.Floor(prop.WorldPositionY / 32f);
                            if (world.Chunks.Props.TryGetPropAt(x, y, out MapProp found) && found.Type == MapPropKind.AncientShrine)
                            {
                                return (x, y);
                            }
                        }
                    }
                }
            }

            throw new InvalidOperationException("Skyhaven has no ancient shrine near its centre.");
        }
    }
}
