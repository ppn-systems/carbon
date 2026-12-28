// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.AI.Components;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Environment;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Survival.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A singleplayer night slept in a bed until dawn (ADR-200 D5 to D10).</summary>
public sealed class NightSleepWorldTests
{
    private const ulong Conn = 31UL;
    private const ulong Friend = 32UL;
    private const ushort Rate = TestWorld.TickRate;

    public enum Against
    {
        OutOfBed,
        ByDay,
        BloodMoon,
        FrozenTime,
        Hunted,
        SomebodyElse,
        Server,
    }

    [Theory]
    [InlineData(22f, 2)]
    [InlineData(2f, 1)]
    public async Task Sleep_TakesEveryWorldToSixOfTheMorningThatComesNext(float hour, int day)
    {
        Night night = new();
        night.LieDownAt(hour);
        ulong before = night.World.CurrentTick;

        (await night.SleepAsync()).Should().Be(OpStatus.Ok);
        night.Step(Rate + 1);

        foreach (AuthoritativeWorld world in night.Directory.Worlds)
        {
            Hour(world).Should().BeApproximately(6f, 0.05f, world.WorldId);
            world.Features.Environment.ComputeDayNumber(world.CurrentTick, Rate).Should().Be(day, world.WorldId);
        }

        (night.World.CurrentTick - before).Should().Be(Rate + 2UL, "the night is passed, not ticked");
        night.Hero.RestMode.Should().Be(RestMode.None, "the player stands up");
        night.News.Should().Equal(NightSleepState.Offered, NightSleepState.Dozing, NightSleepState.Morning);
    }

    [Fact]
    public async Task Sleep_HasNotPassedUntilTheScreenIsDark()
    {
        Night night = new();
        night.LieDownAt(22f);

        (await night.SleepAsync()).Should().Be(OpStatus.Ok);
        night.Step(Rate - 3);

        Hour(night.World).Should().BeInRange(22f, 22.1f);
        night.News.Should().Equal(NightSleepState.Offered, NightSleepState.Dozing);
    }

    [Theory]
    [InlineData(Against.OutOfBed, NightSleepState.None)]
    [InlineData(Against.ByDay, NightSleepState.None)]
    [InlineData(Against.BloodMoon, NightSleepState.BloodMoon)]
    [InlineData(Against.FrozenTime, NightSleepState.TimeFrozen)]
    [InlineData(Against.Hunted, NightSleepState.Hunted)]
    [InlineData(Against.SomebodyElse, NightSleepState.OthersHere)]
    [InlineData(Against.Server, NightSleepState.None)]
    public async Task Sleep_IsRefused_AndNoTimePasses(Against against, NightSleepState told)
    {
        Night night = new(singleplayer: against != Against.Server);
        night.LieDownAt(against == Against.ByDay ? 12f : 22f, lie: against != Against.OutOfBed);
        night.Disturb(against);

        float hour = Hour(night.World);
        (await night.SleepAsync()).Should().Be(OpStatus.Forbidden);
        night.Step(Rate * 2);

        Hour(night.World).Should().BeApproximately(hour, 0.2f);
        night.News.Should().NotContain(NightSleepState.Dozing);
        night.Hero.NightSleep.Should().Be(told);
    }

    [Theory]
    [InlineData(Against.OutOfBed)]
    [InlineData(Against.Hunted)]
    [InlineData(Against.BloodMoon)]
    [InlineData(Against.FrozenTime)]
    [InlineData(Against.SomebodyElse)]
    public async Task Sleep_WhoseOfferGoesAwayInTheDark_EndsAndNothingIsSkipped(Against against)
    {
        Night night = new();
        night.LieDownAt(22f);
        (await night.SleepAsync()).Should().Be(OpStatus.Ok);
        night.Step(Rate / 2);

        night.Disturb(against);
        night.Step(Rate * 2);

        Hour(night.World).Should().BeInRange(22f, 22.2f);
        night.Hero.RestMode.Should().Be(RestMode.None);
        night.News.Should().Contain(NightSleepState.Broken).And.NotContain(NightSleepState.Morning);
    }

    [Fact]
    public async Task Sleep_WakesTheHeroRestedAndWhole_HungrierAndWithEffectsRunDown()
    {
        Night night = new();
        night.LieDownAt(22f);
        PlayerState hero = night.Hero;
        EntityRegistry entities = night.World.Simulation.Entities;
        entities.SetHealth(hero.Entity, new HealthComponent(7f, hero.Stats.MaxHealth));
        hero.CurrentMana = 1f;
        ref NeedsComponent needs = ref entities.GetComponent<NeedsComponent>(hero.Entity);
        needs.Rest = 5f;
        float food = needs.Food;
        night.World.Features.StatusEffects.Apply(hero.Entity, "slowed", Carbon.Combat.Statuses.StatusSource.Monster).Should().BeTrue();

        (await night.SleepAsync()).Should().Be(OpStatus.Ok);
        night.Step(Rate + 1);

        entities.GetHealth(hero.Entity).Current.Should().Be(hero.Stats.MaxHealth);
        hero.CurrentMana.Should().Be(hero.Stats.MaxMana);
        NeedsComponent after = entities.GetComponent<NeedsComponent>(hero.Entity);
        after.Rest.Should().BeApproximately(after.RestMax, 0.5f);
        after.Food.Should().BeLessThan(food - 1f, "200 slept seconds cost food");
        night.World.Features.StatusEffects.HasActiveKey(hero.Entity, "slowed").Should().BeFalse();
        night.World.Features.StatusEffects.HasActiveKey(hero.Entity, "rested").Should().BeTrue();
    }

    [Fact]
    public async Task Sleep_LetsABurningFurnaceWorkTheWholeNight()
    {
        Night night = new();
        night.LieDownAt(22f);
        (int x, int y) = night.Beside(3);
        night.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.Furnace);
        night.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
        ItemCatalog items = night.World.Features.Tables.ItemRules.ItemCatalog;
        FurnaceState loaded = new()
        {
            InputItemId = (ushort)items.ResolveId("copper_ore"),
            InputCount = 200,
            FuelItemId = (ushort)items.ResolveId("coal"),
            FuelCount = 20,
        };
        delta!.Contents.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in loaded);
        night.World.Features.FurnaceRebuild.RebuildLocked();

        (await night.SleepAsync()).Should().Be(OpStatus.Ok);
        night.Step(Rate + 2);

        // 199 slept seconds and the two it was lit awake, five seconds a smelt.
        delta.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out FurnaceState worked).Should().BeTrue();
        worked.OutputCount.Should().Be(40);
        worked.InputCount.Should().Be(160);
        worked.IsSmelting.Should().BeTrue("it burns on");
    }

    private static float Hour(AuthoritativeWorld world) => world.Features.Environment.ComputeTimeOfDayHours(world.CurrentTick, Rate);

    // The shipped worlds with one player in the overworld, and no monster that was not sent for.
    private sealed class Night
    {
        private static readonly CreatureContent s_quiet = Quiet();
        private readonly ManualClock _time = new();

        public Night(bool singleplayer = true)
        {
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            this.Directory = TestWorld.CreateDirectory(this.Sink, d => d with
            {
                SingleplayerMode = singleplayer,
                Time = _time,
                Creatures = s_quiet,
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            this.Enter(Conn, "overworld");
        }

        public RecordingOutboundSink Sink { get; } = new();

        public WorldDirectory Directory { get; }

        public AuthoritativeWorld World => this.Directory.ResolveForConnection(Conn);

        public PlayerState Hero
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
                return hero!;
            }
        }

        public IEnumerable<NightSleepState> News =>
            this.Sink.NightSleeps.Where(n => n.ConnectionId == Conn && n.State != NightSleepState.None).Select(n => n.State);

        public void Enter(ulong connectionId, string worldId)
        {
            this.Directory.TryGetWorld(worldId, out AuthoritativeWorld? world).Should().BeTrue();
            Vector2 spawn = world!.DefaultSpawnWorldPosition;
            CharacterRecord record = new(
                Guid.NewGuid(), Guid.NewGuid(), $"Sleeper{connectionId}", 1, default, spawn.X, spawn.Y, 100f, 100f, 0, [], ManualClock.DefaultStart);
            this.Directory.TryEnterWorld(connectionId, record with { WorldId = worldId }).Status.Should().Be(OpStatus.Ok);
        }

        // A tile east of the player.
        public (int X, int Y) Beside(int tiles)
        {
            Vector2 at = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;
            return ((int)MathF.Floor(at.X / this.World.TileSize) + tiles, (int)MathF.Floor(at.Y / this.World.TileSize));
        }

        public void LieDownAt(float hour, bool lie = true)
        {
            this.Step(2);
            (int x, int y) = this.Beside(1);
            this.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBed);
            foreach (AuthoritativeWorld world in this.Directory.Worlds)
            {
                world.Features.Environment.SetTimeOfDayHours(hour, world.CurrentTick, Rate);
            }

            if (lie)
            {
                this.World.TrySetResting(Conn, rest: true).Should().Be(OpStatus.Ok);
                this.Hero.RestMode.Should().BeOneOf(RestMode.Sleeping, RestMode.SleepingComfortable);
            }

            this.Step(1);
        }

        // Puts in the way what takes the offer of a night from a player lying in bed.
        public void Disturb(Against against)
        {
            switch (against)
            {
                case Against.BloodMoon:
                    this.World.Features.Environment.SetNightEventManual(NightEventKind.BloodMoon, this.World.CurrentTick, Rate);
                    break;
                case Against.FrozenTime:
                    this.World.Features.Environment.SetFreeze(true, this.World.CurrentTick, Rate);
                    break;
                case Against.Hunted:
                    this.SendAHunter();
                    break;
                case Against.SomebodyElse:
                    this.Enter(Friend, "skyhaven");
                    break;
                case Against.OutOfBed when this.Hero.RestMode != RestMode.None:
                    this.World.TrySetResting(Conn, rest: false).Should().Be(OpStatus.Ok);
                    break;
                case Against.OutOfBed:
                case Against.ByDay:
                case Against.Server:
                default:
                    break;
            }
        }

        public void SendAHunter()
        {
            Entity hunter = this.World.Simulation.SpawnEntity(new Vector2(0f, 0f), radius: 4f);
            AiBrainComponent brain = new(AiState.Idle, Vector2.Zero, 0f, 0f, 0f, 0f) { TargetEntity = this.Hero.Entity };
            this.World.Simulation.Entities.SetComponent(hunter, in brain);
        }

        public async Task<OpStatus> SleepAsync()
        {
            ValueTask<WorldMutationOutcome> pending = this.World.Features.SleepRequests.SubmitSleepUntilDawnAsync(Conn);
            this.Step(1);
            return (await pending.ConfigureAwait(true)).Status;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.Directory.StepFixedTick();
                _time.Advance(TestWorld.TickStep);
            }
        }

        private static CreatureContent Quiet()
        {
            CreatureContent loaded = CreatureContent.LoadDefault();
            return loaded with { Spawning = loaded.Spawning with { PlayerBudget = 0 } };
        }
    }
}
