// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Days;
using Carbon.Items.Definitions;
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

    private const ushort Rate = TestWorld.TickRate;

    [Theory]
    [InlineData(22f, 2)]
    [InlineData(2f, 1)]
    public async Task Sleep_TakesEveryWorldToSixOfTheMorningThatComesNext(float hour, int day)
    {
        SleepingHost night = new();
        night.LieDownAt(hour);
        ulong before = night.World.CurrentTick;

        (await night.SleepAsync()).Should().Be(OpStatus.Ok);
        night.Step(Rate + 1);

        foreach (AuthoritativeWorld world in night.Directory.Worlds)
        {
            SleepingHost.HourOf(world).Should().BeApproximately(6f, 0.05f, world.WorldId);
            world.Features.Environment.ComputeDayNumber(world.CurrentTick, Rate).Should().Be(day, world.WorldId);
        }

        (night.World.CurrentTick - before).Should().Be(Rate + 2UL, "the night is passed, not ticked");
        night.Hero.RestMode.Should().Be(RestMode.None, "the player stands up");
        night.News.Should().Equal(NightSleepState.Offered, NightSleepState.Dozing, NightSleepState.Morning);
    }

    [Fact]
    public async Task Sleep_HasNotPassedUntilTheScreenIsDark()
    {
        SleepingHost night = new();
        night.LieDownAt(22f);

        (await night.SleepAsync()).Should().Be(OpStatus.Ok);
        night.Step(Rate - 3);

        SleepingHost.HourOf(night.World).Should().BeInRange(22f, 22.1f);
        night.News.Should().Equal(NightSleepState.Offered, NightSleepState.Dozing);
    }

    [Theory]
    [InlineData(Against.OutOfBed, NightSleepState.None)]
    [InlineData(Against.ByDay, NightSleepState.None)]
    [InlineData(Against.BloodMoon, NightSleepState.BloodMoon)]
    [InlineData(Against.FrozenTime, NightSleepState.TimeFrozen)]
    [InlineData(Against.Hunted, NightSleepState.Hunted)]
    [InlineData(Against.SomebodyElse, NightSleepState.None)]
    [InlineData(Against.Server, NightSleepState.None)]
    public async Task Sleep_IsRefused_AndNoTimePasses(Against against, NightSleepState told)
    {
        SleepingHost night = new(singleplayer: against != Against.Server);
        night.LieDownAt(against == Against.ByDay ? 12f : 22f, lie: against != Against.OutOfBed);
        night.Disturb(against);

        float hour = SleepingHost.HourOf(night.World);
        (await night.SleepAsync()).Should().Be(OpStatus.Forbidden);
        night.Step(Rate * 2);

        SleepingHost.HourOf(night.World).Should().BeApproximately(hour, 0.2f);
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
        SleepingHost night = new();
        night.LieDownAt(22f);
        (await night.SleepAsync()).Should().Be(OpStatus.Ok);
        night.Step(Rate / 2);

        night.Disturb(against);
        night.Step(Rate * 2);

        SleepingHost.HourOf(night.World).Should().BeInRange(22f, 22.2f);
        (night.Hero.RestMode != RestMode.None).Should().Be(against == Against.SomebodyElse, "only what comes for the sleeper wakes them");
        night.News.Should().Contain(NightSleepState.Broken).And.NotContain(NightSleepState.Morning);
    }

    [Fact]
    public async Task Sleep_WakesTheHeroRestedAndWhole_HungrierAndWithEffectsRunDown()
    {
        SleepingHost night = new();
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
        SleepingHost night = new();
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

}
