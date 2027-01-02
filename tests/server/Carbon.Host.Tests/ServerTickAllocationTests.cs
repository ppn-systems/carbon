// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Application.World.Blasts;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Contracts.Maps.Environment;
using Carbon.Maps.Weather;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// AGENTS.md rule 4: the steady-state world tick must not allocate. Eight moving players and the monsters that
/// populate around them are stepped through a real <c>AuthoritativeWorld</c> and the managed bytes allocated on the
/// tick thread are measured (audit round 2, PERF-1).
/// </summary>
public sealed class ServerTickAllocationTests(ITestOutputHelper output)
{
    /// <summary>Ticks run first so chunk streaming, pools and collection capacities reach steady state.</summary>
    private const int WarmupTicks = 900;

    private const int MeasuredTicks = 900;

    /// <summary>
    /// Allowed average bytes per tick. Measured at 136 before PERF-1 and about 2 after. The remainder is monster
    /// respawn (stat sheets, attachment stores; audit ECS-3). Lower this as allocations are removed; never raise it.
    /// </summary>
    internal const double MaxBytesPerTick = 32;

    [Fact]
    public void StepFixedTick_SteadyStateWithPlayersAndMonsters_StaysWithinAllocationBudget()
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 8);
        for (int i = 0; i < WarmupTicks; i++)
        {
            harness.Step();
        }

        AllocationResult window = harness.Measure(MeasuredTicks);
        output.WriteLine($"8 players: {window.BytesPerIteration:F1} B/tick, {window.Elapsed.TotalMilliseconds / MeasuredTicks:F3} ms/tick ({window})");

        window.BytesPerIteration.Should().BeLessThanOrEqualTo(
            MaxBytesPerTick,
            $"the fixed tick is a hot path (AGENTS.md rule 4): no LINQ, closures, boxing or per-tick arrays ({window})");
    }

    [Theory]
    [InlineData(8)]
    [InlineData(LitCharges.Capacity)] // Every player sets one down on the same tick, so the buffer fills and empties at once.
    public void StepFixedTick_WithChargesGoingOffAllTheTime_StaysWithinAllocationBudget(int players)
    {
        ItemSlot stack = new((ushort)ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId("ember_charge"), 20);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, in stack);
        using TickAllocationHarness harness = TickAllocationHarness.Create(players, inventoryBlob: InventoryBinaryCodec.Serialize(bag));
        PlayerState[] heroes = [.. harness.Connections.Select(connection =>
            WorldProbe.Players(harness.World).TryGetByConnection(connection, out PlayerState? hero) ? hero : null!)];
        int setDown = 0;
        int most = 0;
        void Step()
        {
            int before = setDown;
            foreach (PlayerState hero in heroes)
            {
                // A stack never runs out, so every fuse that is done is followed by another charge.
                setDown += 20 - hero.Inventory.GetSlot(0).Quantity;
                hero.Inventory.SetSlot(0, in stack);
                // The charge lies at the feet of the hero who set it, who must live through all of them.
                harness.World.Simulation.Entities.SetHealth(hero.Entity, new HealthComponent(1000f, 1000f));
                Vector2 feet = harness.World.Simulation.Entities.GetTransform(hero.Entity).Position;
                harness.World.EnqueueAttackInput(hero.Session.ConnectionId, 0UL, feet, 0);
            }

            most = Math.Max(most, setDown - before);
            harness.Step();
        }

        for (int i = 0; i < WarmupTicks; i++)
        {
            Step();
        }

        int warm = setDown;
        AllocationResult window = AllocationProbe.Measure(MeasuredTicks, warmupIterations: 0, _ => Step());
        output.WriteLine($"charges: {setDown - warm} set down, {most} at once, {window.BytesPerIteration:F1} B/tick ({window})");

        (setDown - warm).Should().BeGreaterThan(5 * players, "charges went off through the whole run");
        most.Should().Be(players);
        window.BytesPerIteration.Should().BeLessThanOrEqualTo(MaxBytesPerTick, $"charges are part of the hot path ({window})");
    }

    [Fact]
    public void StepFixedTick_InAThunderstorm_StaysWithinAllocationBudget()
    {
        WeatherRules rules = WeatherRules.LoadFromJson("""
            {
              "version": 1, "periodSeconds": 86400, "clearPercent": 42, "rainPercent": 25, "thunderPercent": 33,
              "rainFishingWaitMultiplier": 0.8, "rainMonsterDetectionMultiplier": 0.85,
              "lightningMeanSeconds": 2, "lightningDamageFraction": 0.01, "lightningSpreadTiles": 1
            }
            """);

        // A storm period of this world's key, and a clock that stays in it.
        long period = 0;
        while (rules.Resolve(TestGameplayEntropy.Create(1337UL).WeatherKey, period) != WeatherKind.Thunder)
        {
            period++;
        }

        using TickAllocationHarness harness = TickAllocationHarness.Create(
            players: 8,
            weather: rules,
            time: new ManualClock(DateTimeOffset.UnixEpoch.AddSeconds(period * 86400)));
        for (int i = 0; i < WarmupTicks; i++)
        {
            harness.Step();
        }

        harness.World.CurrentWeather.Should().Be(WeatherKind.Thunder);
        AllocationResult window = harness.Measure(MeasuredTicks);
        output.WriteLine($"storm: {window.BytesPerIteration:F1} B/tick ({window})");

        window.BytesPerIteration.Should().BeLessThanOrEqualTo(MaxBytesPerTick, $"a storm is part of the hot path ({window})");
    }
}
