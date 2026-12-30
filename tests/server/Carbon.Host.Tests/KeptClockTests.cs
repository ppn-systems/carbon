// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Contracts.Maps.Environment;
using Carbon.Infrastructure.Persistence;
using Carbon.Maps.Generators;
using Carbon.Maps.Weather;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A world that is left and started again stands where it was left (ADR-200).</summary>
public sealed class KeptClockTests
{
    private const ushort Rate = TestWorld.TickRate;
    private const long TicksPerHour = (long)(WorldProgression.DefaultDayLengthSeconds * Rate / 24f);

    private const string RainyRules = """
        {
          "version": 1, "periodSeconds": 600, "clearPercent": 50, "rainPercent": 40, "thunderPercent": 10,
          "rainFishingWaitMultiplier": 0.8, "rainMonsterDetectionMultiplier": 0.85,
          "lightningMeanSeconds": 45, "lightningDamageFraction": 0.15, "lightningSpreadTiles": 0
        }
        """;

    public enum Moment
    {
        Dusk,
        AfterMidnight,
        Warning,
        BloodMoon,
        Frozen,
    }

    [Theory]
    [OnEachProvider(Moment.Dusk)]
    [OnEachProvider(Moment.AfterMidnight)]
    [OnEachProvider(Moment.Warning)]
    [OnEachProvider(Moment.BloodMoon)]
    [OnEachProvider(Moment.Frozen)]
    public async Task Restart_AtAnyMoment_StandsWhereItWasLeft(DatabaseProvider provider, Moment moment)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        AuthoritativeWorld left = World(stores.WorldClocks);
        BringTo(left, moment);
        left.StepFixedTick();
        Stand before = Read(left);
        await left.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        AuthoritativeWorld back = World(stores.WorldClocks);
        await back.InitializeFromStoreAsync().ConfigureAwait(true);
        Stand restored = Read(back);
        back.StepFixedTick();

        restored.Should().Be(before);
        Read(back).Should().Be(before with { Hour = Read(back).Hour }, "a restart neither makes nor ends a blood moon");
        Read(back).Hour.Should().BeApproximately(before.Hour, 0.01f);
    }

    [Fact]
    public async Task Restart_NewWorld_BeginsOnDayOneAtTen()
    {
        AuthoritativeWorld world = World(new InMemoryWorldClockStore());

        await world.InitializeFromStoreAsync().ConfigureAwait(true);

        Stand stand = Read(world);
        stand.Day.Should().Be(1);
        stand.Hour.Should().Be(10f);
        stand.Event.Should().Be(NightEventKind.None);
    }

    [Theory]
    [OnEachProvider]
    public async Task Restart_TwelveDaysIn_DoesNotForceABloodMoon(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        IWorldClockStore store = stores.WorldClocks;
        AuthoritativeWorld left = World(store);
        Pass(left, (19 * 24L) + 11);
        left.Features.Environment.SetNightEventManual(NightEventKind.BloodMoon, left.CurrentTick, Rate);
        Pass(left, 16);
        left.StepFixedTick();
        Read(left).Event.Should().Be(NightEventKind.None, "the night after the last blood moon has none");
        await left.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        AuthoritativeWorld back = World(store);
        await back.InitializeFromStoreAsync().ConfigureAwait(true);
        Read(back).Day.Should().Be(21, "the day that was kept is the day of the return");
        Pass(back, 9);
        back.StepFixedTick();

        Read(back).Event.Should().Be(NightEventKind.None);
    }

    [Fact]
    public async Task Restart_InABloodMoon_EndsItAtDawnAndAnnouncesNoneAgain()
    {
        InMemoryWorldClockStore store = new();
        AuthoritativeWorld left = World(store);
        Pass(left, 48);
        BringTo(left, Moment.BloodMoon);
        left.StepFixedTick();
        await left.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        AuthoritativeWorld back = World(store);
        Heard heard = new();
        back.Shared.LifecycleObserver.Set(heard);

        await back.InitializeFromStoreAsync().ConfigureAwait(true);
        Read(back).Day.Should().Be(3);
        Read(back).Event.Should().Be(NightEventKind.BloodMoon);
        Read(back).Phase.Should().Be(NightEventPhase.Active);
        back.StepFixedTick();
        List<WorldLifecycleEventKind> onReturn = [.. heard.Kinds];
        Pass(back, 10);
        back.StepFixedTick();

        onReturn.Should().BeEmpty("the night and its blood moon began before the restart");
        Read(back).Event.Should().Be(NightEventKind.None);
    }

    [Theory]
    [OnEachProvider]
    public async Task Restart_WithADebugStartHour_StartsAtThatHourOfTheKeptDay(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        IWorldClockStore store = stores.WorldClocks;
        AuthoritativeWorld left = World(store);
        Pass(left, 48);
        await left.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        AuthoritativeWorld back = World(store);

        await back.InitializeFromStoreAsync().ConfigureAwait(true);
        _ = back.ApplyDebugOverrides(new WorldDebugOverrides { StartHour = 7f });

        Read(back).Hour.Should().BeApproximately(7f, 0.01f);
        Read(back).Day.Should().Be(3);
    }

    [Theory]
    [OnEachProvider]
    public async Task Restart_EveryWorldOfAServer_KeepsItsOwnClock(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        IWorldClockStore store = stores.WorldClocks;
        WorldDirectory left = Directory(store);
        Pass(Of(left, "skyhaven"), 8);
        Pass(Of(left, "overworld"), 16);
        await left.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        WorldDirectory back = Directory(store);
        await back.InitializeAllFromStoreAsync().ConfigureAwait(true);

        Read(Of(back, "skyhaven")).Hour.Should().Be(18f);
        Read(Of(back, "skyhaven")).Day.Should().Be(1);
        Read(Of(back, "overworld")).Hour.Should().Be(2f);
        Read(Of(back, "overworld")).Day.Should().Be(2);
    }

    [Theory]
    [OnEachProvider]
    public async Task Restart_InWeather_HoldsItForTheTimeItHadLeftAndThenFollowsTheTimetable(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        IWorldClockStore store = stores.WorldClocks;
        ManualClock time = new(DateTimeOffset.UnixEpoch);
        WeatherRules rules = WeatherRules.LoadFromJson(RainyRules);
        AuthoritativeWorld left = World(store, time, rules);
        time.Advance(TimeSpan.FromSeconds(100));
        left.StepFixedTick();
        WeatherKind scheduled = Read(left).Weather;
        WeatherKind set = scheduled == WeatherKind.Thunder ? WeatherKind.Rain : WeatherKind.Thunder;
        left.Features.Environment.SetWeather(set);
        await left.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        time.Advance(TimeSpan.FromDays(3));
        AuthoritativeWorld back = World(store, time, rules);
        await back.InitializeFromStoreAsync().ConfigureAwait(true);
        back.StepFixedTick();
        time.Advance(TimeSpan.FromSeconds(499));
        back.StepFixedTick();
        WeatherKind stillHeld = Read(back).Weather;
        time.Advance(TimeSpan.FromSeconds(1));
        back.StepFixedTick();

        stillHeld.Should().Be(set);
        AuthoritativeWorld never = World(new InMemoryWorldClockStore(), time, rules);
        never.StepFixedTick();
        Read(back).Weather.Should().Be(Read(never).Weather);
    }

    private static AuthoritativeWorld World(IWorldClockStore store, ManualClock? time = null, WeatherRules? weather = null)
    {
        GameplayEntropy entropy = TestGameplayEntropy.Create(5UL, 0UL);
        return TestWorld.Create(new TestSinks(), d => d with
        {
            WorldClocks = store,
            Time = time ?? new ManualClock(),
            Weather = weather,
            Entropy = entropy,
        });
    }

    private static WorldDirectory Directory(IWorldClockStore store) =>
        TestWorld.CreateDirectory(new TestSinks(), d => d with { WorldClocks = store });

    private static AuthoritativeWorld Of(WorldDirectory directory, string worldId)
    {
        directory.TryGetWorld(worldId, out AuthoritativeWorld? world).Should().BeTrue();
        return world!;
    }

    private static void Pass(AuthoritativeWorld world, long hours) =>
        world.Features.Environment.AddTimeTicks(hours * TicksPerHour, Rate);

    private static void BringTo(AuthoritativeWorld world, Moment moment)
    {
        WorldEnvironmentState environment = world.Features.Environment;
        switch (moment)
        {
            case Moment.Dusk:
                Pass(world, 8);
                break;
            case Moment.AfterMidnight:
                Pass(world, 16);
                break;
            case Moment.Warning:
                Pass(world, 8);
                environment.SetNightEventManual(NightEventKind.BloodMoon, world.CurrentTick, Rate);
                break;
            case Moment.BloodMoon:
                Pass(world, 10);
                environment.SetNightEventManual(NightEventKind.BloodMoon, world.CurrentTick, Rate);
                break;
            case Moment.Frozen:
                Pass(world, 4);
                environment.SetFreeze(true, world.CurrentTick, Rate);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(moment), moment, null);
        }
    }

    private static Stand Read(AuthoritativeWorld world)
    {
        WorldEnvironmentState environment = world.Features.Environment;
        return new Stand(
            environment.ComputeDayNumber(world.CurrentTick, Rate),
            environment.ComputeTimeOfDayHours(world.CurrentTick, Rate),
            environment.IsTimeFrozen,
            environment.ActiveNightEvent,
            environment.NightEventPhase,
            environment.Weather);
    }

    private readonly record struct Stand(
        int Day, float Hour, bool IsFrozen, NightEventKind Event, NightEventPhase Phase, WeatherKind Weather);

    private sealed class Heard : IWorldLifecycleObserver
    {
        public List<WorldLifecycleEventKind> Kinds { get; } = [];

        public void OnWorldEvent(in WorldLifecycleEvent worldEvent) => this.Kinds.Add(worldEvent.Kind);
    }
}
