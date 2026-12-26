// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Weather;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Weather through a real world (ADR-091): the schedule, the rain effects, lightning and the shelters.</summary>
public sealed class WeatherWorldTests
{
    private const ulong Conn = 91UL;
    private const int TickRate = 30;
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    [Fact]
    public void Schedule_SamePeriodAfterARestart_GivesTheSameWeather_AndTheWorldSeedDoesNotDecideIt()
    {
        List<WeatherKind> first = Sequence(seed: 1337UL, secret: 1UL, bootSalt: 1UL);

        Sequence(seed: 1337UL, secret: 1UL, bootSalt: 2UL).Should().Equal(first, "a restart changes only the boot salt");
        Sequence(seed: 4242UL, secret: 1UL, bootSalt: 1UL).Should().Equal(first, "the public world seed plays no part");
        Sequence(seed: 1337UL, secret: 2UL, bootSalt: 1UL).Should().NotEqual(first, "the secret key decides");

        static List<WeatherKind> Sequence(ulong seed, ulong secret, ulong bootSalt)
        {
            Fixture f = new(seed: seed, secret: secret, bootSalt: bootSalt);
            List<WeatherKind> seen = [];
            for (int i = 0; i < 40; i++)
            {
                f.Step(1);
                seen.Add(f.Weather);
                f.Clock.Advance(TimeSpan.FromSeconds(600));
            }

            return seen;
        }
    }

    [Theory]
    [InlineData(WeatherKind.Clear, WeatherKind.Rain, false)]
    [InlineData(WeatherKind.Rain, WeatherKind.Clear, true)]
    public void AdminsWeather_LeavesTheScheduleThatWatersThePlots(WeatherKind scheduled, WeatherKind set, bool rains)
    {
        Fixture f = new(start: scheduled);

        f.AdminWeather(set);

        f.Sink.EnvironmentSyncs[^1].Environment.Weather.Should().Be(set);
        f.Sink.EnvironmentSyncs[^1].Environment.ScheduleRains.Should().Be(rains);
    }

    [Fact]
    public void NewPeriod_OfTheWeatherAlreadyShown_StillTellsThatItRainsBySchedule()
    {
        Fixture f = new(start: WeatherKind.Clear);
        while (f.Rules.Resolve(f.Entropy.WeatherKey, f.Period + 1) == WeatherKind.Clear)
        {
            f.Clock.Advance(TimeSpan.FromSeconds(600));
            f.Step(1);
        }

        f.AdminWeather(f.Rules.Resolve(f.Entropy.WeatherKey, f.Period + 1));
        f.Sink.EnvironmentSyncs.Clear();
        f.Clock.Advance(TimeSpan.FromSeconds(600));
        f.Step(1);

        f.Sink.EnvironmentSyncs.Should().ContainSingle(s => s.ConnectionId == Conn).Which.Environment.ScheduleRains.Should().BeTrue();
    }

    [Fact]
    public void NewPeriod_ChangesTheWeatherAndTellsPlayers_AndAnAdminsWeatherWinsUntilThen()
    {
        Fixture f = new(start: WeatherKind.Clear);
        f.AdminWeather(WeatherKind.Rain);
        f.Step(5 * TickRate);
        f.Weather.Should().Be(WeatherKind.Rain, "the admin wins while the period runs");

        f.Sink.EnvironmentSyncs.Clear();
        f.Clock.Advance(TimeSpan.FromSeconds(600));
        f.Step(1);

        WeatherKind scheduled = f.Rules.Resolve(f.Entropy.WeatherKey, f.Period);
        f.Weather.Should().Be(scheduled);
        if (scheduled != WeatherKind.Rain)
        {
            f.Sink.EnvironmentSyncs.Should().ContainSingle(s => s.ConnectionId == Conn).Which.Environment.Weather.Should().Be(scheduled);
        }
    }

    [Theory]
    [InlineData(WorldKind.TownHub)]
    [InlineData(WorldKind.Dungeon)]
    public void SkyhavenAndCaverns_AreAlwaysClear_AndRainEvenOnCommandDoesNothingThere(WorldKind kind)
    {
        Fixture f = new(start: WeatherKind.Thunder, kind: kind, meanStrikeSeconds: 1);
        f.Weather.Should().Be(WeatherKind.Clear);

        f.AdminWeather(WeatherKind.Thunder);
        f.Ignite();
        f.Step(3 * TickRate);

        f.IsBurning.Should().BeTrue("no rain effect applies outside the Overworld");
        f.Sink.LightningWarnings.Should().BeEmpty();
        f.World.DetectionScaleAt(f.HeroPosition).Should().Be(1f);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Rain_PutsOutBurning_OnlyUnderTheOpenSky(bool roofed, bool stillBurning)
    {
        Fixture f = new(start: WeatherKind.Rain);
        if (roofed)
        {
            f.Roof(f.HeroTileX, f.HeroTileY);
        }

        f.Ignite();
        f.Step(2);

        f.IsBurning.Should().Be(stillBurning);
    }

    [Theory]
    [InlineData(WeatherKind.Clear, false, 6 * TickRate)]
    [InlineData(WeatherKind.Rain, false, (int)(6 * TickRate * 0.8f))]
    [InlineData(WeatherKind.Rain, true, 6 * TickRate)]
    public void Rain_ShortensTheWaitForABite_OnlyUnderTheOpenSky(WeatherKind weather, bool roofed, int waitTicks)
    {
        Fixture f = new(start: weather);
        if (roofed)
        {
            f.Roof(f.HeroTileX, f.HeroTileY);
        }

        f.World.TryFishingCast(Conn, f.HeroTileX + 3, f.HeroTileY).Should().Be(OpStatus.Ok);
        ulong cast = f.World.CurrentTick;
        while (!f.Sink.FishingStatuses.Any(s => s.Phase == FishingPhase.Bite))
        {
            f.Step(1);
            (f.World.CurrentTick - cast).Should().BeLessThan(13 * TickRate);
        }

        // The test rod waits exactly six seconds.
        ((int)(f.World.CurrentTick - cast)).Should().BeInRange(waitTicks, waitTicks + 1);
    }

    [Theory]
    [InlineData(WeatherKind.Clear, false, 1f)]
    [InlineData(WeatherKind.Rain, false, 0.85f)]
    [InlineData(WeatherKind.Thunder, false, 0.85f)]
    [InlineData(WeatherKind.Rain, true, 1f)]
    public void Rain_ShortensHowFarMonstersNotice_OnlyUnderTheOpenSky(WeatherKind weather, bool roofed, float scale)
    {
        Fixture f = new(start: weather);
        if (roofed)
        {
            f.Roof(f.HeroTileX, f.HeroTileY);
        }

        f.World.DetectionScaleAt(f.HeroPosition).Should().Be(scale);
    }

    [Fact]
    public void Strike_WarnsOneAndAHalfSecondsAhead_ThenTakesAShareOfMaximumHealth()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        (float x, float y, ulong strikeTick) = f.StepToWarning();

        ((int)(strikeTick - f.World.CurrentTick)).Should().Be(45);
        new Vector2(x, y).Should().Be(f.HeroPosition, "the test strikes on the player");
        float full = f.Health;
        f.Step(44);
        f.Health.Should().Be(full, "the strike has not landed");
        f.Step(1);

        f.Health.Should().Be(full - (f.MaxHealth * 0.15f));
    }

    [Fact]
    public void Storm_EndingWithAStrikeOnItsWay_StillLandsIt()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        (float _, float _, ulong strikeTick) = f.StepToWarning();
        float full = f.Health;

        f.AdminWeather(WeatherKind.Clear);
        f.Step((int)(strikeTick - f.World.CurrentTick) - 1);
        f.Health.Should().Be(full, "the strike has not landed");
        f.Step(1);

        f.Health.Should().Be(full - (f.MaxHealth * 0.15f));
    }

    [Fact]
    public void Strike_DueInTheTickANewOneIsWarned_LandsAndTheNewOneIsOnItsWay()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        const ulong warningTicks = 45UL;
        HashSet<ulong> due = [];
        int seen = 0;
        for (int i = 0; i < 120 * TickRate; i++)
        {
            f.SetHealth(f.MaxHealth);
            f.Step(1);
            ulong now = f.World.CurrentTick;
            bool lands = due.Contains(now);
            bool warns = false;
            for (; seen < f.Sink.LightningWarnings.Count; seen++)
            {
                ulong strikeTick = f.Sink.LightningWarnings[seen].StrikeTick;
                (strikeTick - now).Should().Be(warningTicks);
                due.Add(strikeTick);
                warns = true;
            }

            f.Health.Should().Be(lands ? f.MaxHealth - (f.MaxHealth * 0.15f) : f.MaxHealth, "a strike lands on its tick and on no other");
            if (lands && warns)
            {
                return;
            }
        }

        throw new InvalidOperationException("no tick had a strike that landed and a warning of the next");
    }

    [Fact]
    public void Strike_MissesWhoLeavesTheRing()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        (float x, float y, ulong _) = f.StepToWarning();
        float full = f.Health;

        f.MoveHero(new Vector2(x + (1.6f * 32f), y));
        f.Step(45);

        f.Health.Should().Be(full);
    }

    [Fact]
    public void Strike_LeavesAPlayerWithOneHealth_AndDamagesNoStructure()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        f.World.Chunks.Buildings.PlaceStructure(f.HeroTileX + 1, f.HeroTileY, TestStructures.Blueprint(StructureKind.Stove));
        f.World.Chunks.Buildings.TryGetStructure(f.HeroTileX + 1, f.HeroTileY, out StructureTile before).Should().BeTrue();
        _ = f.StepToWarning();
        f.Step(44);
        f.SetHealth(5f);
        f.Step(1);

        f.Health.Should().Be(1f);
        f.Hero.IsDead.Should().BeFalse();
        f.World.Chunks.Buildings.TryGetStructure(f.HeroTileX + 1, f.HeroTileY, out StructureTile after).Should().BeTrue();
        after.Should().Be(before);
    }

    [Fact]
    public void Storm_RaisesNoStrikeForDuelists_AndTakesNothingFromThem()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        f.StartDuel();
        float full = f.Health;
        float opponent = f.HealthOf(92UL);

        f.Step(8 * TickRate);

        f.Hero.Bout.Should().NotBeNull("the duel is still running");
        f.Sink.LightningWarnings.Should().BeEmpty();
        f.Health.Should().Be(full);
        f.HealthOf(92UL).Should().Be(opponent);
    }

    [Fact]
    public void Strike_MissesWhoStepsUnderARoofAfterTheWarning()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        _ = f.StepToWarning();
        float full = f.Health;

        f.Roof(f.HeroTileX, f.HeroTileY);
        f.Step(45);

        f.Health.Should().Be(full);
    }

    [Fact]
    public void Strike_OnASailor_WearsTheBoatLikeAnyHit()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        int slot = f.Hero.Session.SelectedHotbarSlot;
        f.Hero.Inventory.SetSlot(slot, new ItemSlot((ushort)s_economy.ItemRules.ItemCatalog.ResolveId("wood_boat"), 1, InstanceId: 2, Durability: 120f));
        f.MoveHero(new Vector2((f.HeroTileX + 4.5f) * 32f, (f.HeroTileY + 0.5f) * 32f));
        _ = f.StepToWarning();
        float full = f.Health;

        f.Step(45);

        f.Health.Should().BeLessThan(full);
        f.Hero.Inventory.GetSlot(slot).Durability.Should().Be(115f);
    }

    [Fact]
    public void Strike_LeavesAFighterInADuelAlone()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        _ = f.StepToWarning();
        f.StartDuel();
        float full = f.Health;

        f.Step(45);

        f.Health.Should().Be(full);
    }

    [Fact]
    public void Strike_KillsAMonster_ThatPaysNothing()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        (float x, float y, ulong _) = f.StepToWarning();
        Entity monster = f.SummonMonsterAt(new Vector2(x, y));
        f.World.Simulation.Entities.SetHealth(monster, new HealthComponent(1f, 100f));
        f.MoveHero(new Vector2(x + (10f * 32f), y));
        ulong power = f.Hero.Power;
        int items = f.Hero.Inventory.Slots.ToArray().Sum(s => s.Quantity);

        f.Step(45);

        f.World.Simulation.Entities.IsAlive(monster).Should().BeFalse();
        f.Hero.Power.Should().Be(power);
        f.Hero.Inventory.Slots.ToArray().Sum(s => s.Quantity).Should().Be(items);
        f.World.Simulation.Entities.GetPool<Carbon.Items.Components.LootDropComponent>().EntitySlots.Length.Should().Be(0);
    }

    [Fact]
    public void Strike_PassesOverTheEventBoss()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        (float x, float y, ulong _) = f.StepToWarning();
        Entity monster = f.SummonMonsterAt(new Vector2(x, y));
        WorldProbe.BossFight(f.World).Raise(monster, 20, 100f, 100f, 60);
        f.World.Simulation.Entities.SetHealth(monster, new HealthComponent(1f, 100f));
        f.MoveHero(new Vector2(x + (10f * 32f), y));

        f.Step(45);

        f.World.Simulation.Entities.IsAlive(monster).Should().BeTrue();
        f.World.Simulation.Entities.GetHealth(monster).Current.Should().Be(1f);
    }

    [Fact]
    public void Storm_NeverStrikesSomeoneUnderARoof()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        f.Roof(f.HeroTileX, f.HeroTileY);

        f.Step(20 * TickRate);

        f.Sink.LightningWarnings.Should().BeEmpty();
    }

    [Fact]
    public void Village_IsNeverStruck_ButRainStillFallsThere()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        PointOfInterest village = f.FindVillage();
        f.MoveHero(new Vector2((village.TileX + 0.5f) * 32f, (village.TileY + 0.5f) * 32f));
        f.World.Chunks.Buildings.Roofs.IsRoofedAt(village.TileX, village.TileY).Should().BeFalse("the test stands in the open");
        f.Ignite();
        f.Step(2);
        f.IsBurning.Should().BeFalse("a village is under the open sky");

        f.Step(20 * TickRate);

        f.Sink.LightningWarnings.Should().BeEmpty();
    }

    [Fact]
    public void Warning_GoesOnlyToPlayersWhoCanSeeTheSpot()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        f.EnterFar(92UL, new Vector2(400f * 32f, 0f));

        f.Step(10 * TickRate);

        f.Sink.LightningWarnings.Where(w => Vector2.Distance(new Vector2(w.X, w.Y), f.HeroPosition) < 64f)
            .Should().NotBeEmpty().And.OnlyContain(w => w.ConnectionId == Conn);
    }

    [Fact]
    public void Lightning_DoesNotHurtAProtectedPlayer()
    {
        Fixture f = new(start: WeatherKind.Thunder, meanStrikeSeconds: 1);
        f.Hero.ProtectedUntilTick = ulong.MaxValue;
        float before = f.Health;

        f.Step(10 * TickRate);

        f.Sink.LightningWarnings.Should().NotBeEmpty();
        f.Health.Should().Be(before);
    }

    private sealed class Fixture
    {
        private const string Json = """
            {
              "version": 1, "periodSeconds": 600, "clearPercent": 65, "rainPercent": 25, "thunderPercent": 10,
              "rainFishingWaitMultiplier": 0.8, "rainMonsterDetectionMultiplier": 0.85,
              "lightningMeanSeconds": MEAN, "lightningDamageFraction": 0.15, "lightningSpreadTiles": 0
            }
            """;

        private readonly InventoryContainer _bag;

        public Fixture(
            WeatherKind? start = null,
            WorldKind kind = WorldKind.Overworld,
            float meanStrikeSeconds = 45,
            ulong seed = 1337UL,
            ulong secret = 5UL,
            ulong bootSalt = 0UL)
        {
            this.Rules = WeatherRules.LoadFromJson(Json.Replace("MEAN", meanStrikeSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
            this.Entropy = TestGameplayEntropy.Create(secret, bootSalt);
            if (start is { } wanted)
            {
                // The first period the schedule gives the wanted weather.
                while (this.Rules.Resolve(this.Entropy.WeatherKey, this.Period) != wanted)
                {
                    this.Clock.Advance(TimeSpan.FromSeconds(600));
                }
            }

            // One rod that always waits six seconds.
            string fishing = File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "fishing.json"))
                .Replace("\"minWaitSeconds\": 6, \"maxWaitSeconds\": 12", "\"minWaitSeconds\": 6, \"maxWaitSeconds\": 6", StringComparison.Ordinal);
            static string Read(string file) => File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, file));
            GameEconomy economy = GameEconomy.Load(
                Read("items.json"), Read("recipes.json"), Read("economy.json"), Read("crafting_fees.json"), Read("loot.json"), Read("enhancement.json"), Read("repair.json"), fishingJson: fishing);

            this.World = TestWorld.Create(this.Sink, d => d with
            {
                WorldSeed = seed,
                TickRate = TickRate,
                WorldKind = kind,
                Economy = economy,
                Entropy = this.Entropy,
                Time = this.Clock,
                Weather = this.Rules,
            });

            this.HeroTileX = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f);
            this.HeroTileY = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f);
            for (int y = this.HeroTileY - 1; y <= this.HeroTileY + 1; y++)
            {
                for (int x = this.HeroTileX - 2; x <= this.HeroTileX + 6; x++)
                {
                    bool water = x >= this.HeroTileX + 3;
                    float elevation = water ? WaterDepth.ToElevation(0.02f) : 0.5f;
                    this.World.Chunks.LayTile(x, y, new MapTile(water ? BiomeKind.ShallowWater : BiomeKind.LushPlains, elevation, 0.5f, 0.5f, false, 0));
                }
            }

            _bag = new InventoryContainer(PlayerInventoryLayout.TotalCapacity);
            _bag.SetSlot(0, new ItemSlot((ushort)s_economy.ItemRules.ItemCatalog.ResolveId("wood_rod"), 1, InstanceId: 1, Durability: 60f));
            this.Enter(Conn, new Vector2((this.HeroTileX + 0.5f) * 32f, (this.HeroTileY + 0.5f) * 32f));
            this.Step(1);
        }

        public ManualClock Clock { get; } = new(DateTimeOffset.UnixEpoch);

        /// <summary>The ten minute weather period the clock is in.</summary>
        public long Period => this.Clock.Now.ToUnixTimeSeconds() / 600;

        public WeatherRules Rules { get; }

        public Application.World.Entropy.GameplayEntropy Entropy { get; }

        public AuthoritativeWorld World { get; }

        public RecordingOutboundSink Sink { get; } = new();

        public int HeroTileX { get; }

        public int HeroTileY { get; }

        public PlayerState Hero
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        public Vector2 HeroPosition => this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;

        public float Health => this.World.Simulation.Entities.GetHealth(this.Hero.Entity).Current;

        public float MaxHealth => this.World.Simulation.Entities.GetHealth(this.Hero.Entity).Max;

        public WeatherKind Weather => this.World.CurrentWeather;

        public bool IsBurning => this.World.StatusRules.HasActiveKey(this.Hero.Entity, "burning");

        public void Ignite() => _ = this.World.StatusRules.Apply(this.Hero.Entity, "burning", Carbon.Combat.Statuses.StatusSource.Monster);

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public void AdminWeather(WeatherKind weather)
        {
            _ = this.World.Features.Admin.SubmitAdminActionAsync(new WorldAdminRequest(WorldAdminActionKind.SetWeather, Conn, Weather: weather)).AsTask();
            this.Step(1);
        }

        public (float X, float Y, ulong StrikeTick) StepToWarning()
        {
            for (int i = 0; i < 5 * TickRate; i++)
            {
                this.Step(1);
                if (this.Sink.LightningWarnings.Count > 0)
                {
                    (ulong _, float x, float y, ulong tick) = this.Sink.LightningWarnings[0];
                    return (x, y, tick);
                }
            }

            throw new InvalidOperationException("no warning within 5 seconds of a storm");
        }

        public void Roof(int tileX, int tileY) =>
            this.World.Chunks.Buildings.PlaceStructure(
                tileX,
                tileY,
                TestStructures.Blueprint(StructureKind.WoodFloor) with { HasRoof = true });

        public void SetHealth(float value) =>
            this.World.Simulation.Entities.SetHealth(this.Hero.Entity, new HealthComponent(value, this.MaxHealth));

        public void MoveHero(Vector2 to)
        {
            ref Carbon.Simulation.ECS.Components.Transform2D transform = ref this.World.Simulation.Entities.GetTransform(this.Hero.Entity);
            transform.Position = to;
        }

        public Entity SummonMonsterAt(Vector2 at)
        {
            _ = this.World.Features.Admin.SubmitAdminActionAsync(new WorldAdminRequest(
                WorldAdminActionKind.SummonCreature,
                Conn,
                StringArg0: "wild_slime",
                FloatArg0: MathF.Floor(at.X / 32f),
                FloatArg1: MathF.Floor(at.Y / 32f),
                IntArg1: 1L)).AsTask();
            this.Step(1);
            EntityRegistry entities = this.World.Simulation.Entities;
            ReadOnlySpan<int> slots = entities.GetPool<AiBrainComponent>().EntitySlots;
            Entity nearest = default;
            float best = float.MaxValue;
            for (int i = 0; i < slots.Length; i++)
            {
                Entity candidate = entities.GetEntity(slots[i]);
                float distance = Vector2.Distance(entities.GetTransform(candidate).Position, at);
                if (distance < best)
                {
                    (nearest, best) = (candidate, distance);
                }
            }

            ref Carbon.Simulation.ECS.Components.Transform2D transform = ref entities.GetTransform(nearest);
            transform.Position = at;

            // Hold it still: without a brain it cannot chase the player out of the ring.
            _ = entities.RemoveComponent<AiBrainComponent>(nearest);
            entities.SetVelocity(nearest, new Carbon.Simulation.ECS.Components.Velocity2D(0f, 0f, 0f));
            return nearest;
        }

        public PointOfInterest FindVillage()
        {
            PointOfInterestResolver landmarks = this.World.Chunks.Generator.Landmarks!;
            for (int y = -12; y <= 12; y++)
            {
                for (int x = -12; x <= 12; x++)
                {
                    PointOfInterest site = landmarks.GetSite(x, y);
                    if (site.Type != PointOfInterestKind.None && !this.World.Chunks.Buildings.Roofs.IsRoofedAt(site.TileX, site.TileY))
                    {
                        return site;
                    }
                }
            }

            throw new InvalidOperationException("no village found");
        }

        public void StartDuel()
        {
            this.EnterFar(92UL, new Vector2(2f * 32f, 0f));
            this.World.DuelRules.ApplyLocked(Conn, DuelAction.Invite, this.NetworkId(92UL)).Should().Be(DuelResult.None);
            this.World.DuelRules.ApplyLocked(92UL, DuelAction.Accept, this.NetworkId(Conn)).Should().Be(DuelResult.None);
            this.Hero.Bout.Should().NotBeNull();
        }

        public float HealthOf(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return this.World.Simulation.Entities.GetHealth(state!.Entity).Current;
        }

        public ulong NetworkId(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!.Session.PlayerNetworkId;
        }

        public void EnterFar(ulong connection, Vector2 offset) => this.Enter(connection, this.HeroPosition + offset);

        private void Enter(ulong connection, Vector2 at)
        {
            CharacterRecord hero = new(
                Guid.NewGuid(),
                Guid.NewGuid(),
                $"Weather{connection}",
                Power: 100UL,
                Look: default,
                PositionX: at.X,
                PositionY: at.Y,
                CurrentHealth: 100f,
                MaxHealth: 100f,
                SelectedHotbarSlot: 0,
                InventoryBlob: InventoryBinaryCodec.Serialize(_bag),
                UpdatedAtUtc: DateTimeOffset.UnixEpoch,
                Flags: CharacterTraits.StarterLoadoutGranted);
            this.World.TryEnterWorld(connection, hero).Status.Should().Be(OpStatus.Ok);
        }
    }
}
