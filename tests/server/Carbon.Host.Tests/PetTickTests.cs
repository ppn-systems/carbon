// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Creatures.Pets;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// AGENTS.md rule 4 with every character followed by a pet (ADR-104), and what 200 such players cost a tick. The timing
/// report runs only with <c>CARBON_TICK_TIMING=1</c>.
/// </summary>
public sealed class PetTickTests(ITestOutputHelper output)
{
    private const int WarmupTicks = 900;
    private const int MeasuredTicks = 900;

    // One of each trait: fetch, warn, distract, slow, glow and prospect.
    private static readonly ushort[] s_species = [101, 131, 118, 103, 123, 102];

    [Fact]
    public void StepFixedTick_SteadyStateWithPets_StaysWithinAllocationBudget()
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 8);
        PlayerState[] players = Prepare(harness, withPets: true);
        for (int i = 0; i < WarmupTicks; i++)
        {
            harness.Step();
        }

        AllocationResult window = harness.Measure(MeasuredTicks);
        output.WriteLine($"8 players with pets: {window.BytesPerIteration:F1} B/tick ({window})");

        players.Should().OnlyContain(p => p.Companion.Body.IsOut, "the measurement is of pets that are out");
        window.BytesPerIteration.Should().BeLessThanOrEqualTo(
            ServerTickAllocationTests.MaxBytesPerTick,
            $"pets are stepped on the fixed tick, a hot path (AGENTS.md rule 4) ({window})");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StepFixedTick_TwoHundredPlayers_ReportsTiming(bool withPets)
    {
        if (Environment.GetEnvironmentVariable("CARBON_TICK_TIMING") != "1")
        {
            return;
        }

        using TickAllocationHarness harness = TickAllocationHarness.Create(200, offset: static i => new Vector2(i % 10, i / 10) * 32f);
        _ = Prepare(harness, withPets);
        for (int i = 0; i < 600; i++)
        {
            harness.Step();
        }

        double[] milliseconds = new double[MeasuredTicks];
        double total = 0d;
        AllocationWindow window = AllocationProbe.Start();
        for (int i = 0; i < MeasuredTicks; i++)
        {
            long start = Stopwatch.GetTimestamp();
            harness.Step();
            milliseconds[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            total += milliseconds[i];
        }

        long bytes = window.Stop(MeasuredTicks).Bytes;
        Array.Sort(milliseconds);
        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"TICK players=200 pets={withPets} mean={total / MeasuredTicks:F3} p50={milliseconds[MeasuredTicks / 2]:F3} p99={milliseconds[MeasuredTicks * 99 / 100]:F3} ms bytes/tick={(double)bytes / MeasuredTicks:F1}");
        output.WriteLine(line);
        if (Environment.GetEnvironmentVariable("CARBON_TICK_TIMING_FILE") is { Length: > 0 } path)
        {
            System.IO.File.AppendAllText(path, line + Environment.NewLine);
        }
    }

    private static PlayerState[] Prepare(TickAllocationHarness harness, bool withPets)
    {
        PlayerState[] players = new PlayerState[harness.Connections.Count];
        for (int i = 0; i < players.Length; i++)
        {
            harness.World.Players.TryGetByConnection(harness.Connections[i], out PlayerState? state).Should().BeTrue();
            players[i] = state!;
            players[i].IsGodMode = true;
            if (withPets)
            {
                players[i].Pets.TryAdd(s_species[i % s_species.Length]).Should().BeTrue();
                players[i].Pets.TryChoose(0).Should().BeTrue();
                // One sent home knocked out, its wait not over within the run.
                players[i].Pets.TryAdd(new PetRecord(101, health: 0f, knockedOutUntilMs: long.MaxValue)).Should().BeTrue();
                players[i].Companion.News.Stir();
            }
        }

        return players;
    }
}
