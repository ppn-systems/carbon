// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// Reports what a populated world tick costs (p50, p99, bytes) for 1, 50 and 200 players, gathered in one place or
/// spread out, and for 200 spread players who each have a pet out. It measures and asserts nothing, so it does nothing
/// unless <c>CARBON_TICK_TIMING=1</c> is set; see <c>docs/technical/performance.md</c>.
/// </summary>
public sealed class TickTimingReport(ITestOutputHelper output)
{
    private const int WarmupTicks = 600;
    private const int MeasuredTicks = 900;

    /// <summary>Spread players stand this far apart, so no two share a view or a monster.</summary>
    private const float SpreadSpacing = 3072f;

    // One of each trait: fetch, warn, distract, slow, glow and prospect.
    private static readonly ushort[] s_species = [101, 131, 118, 103, 123, 102];

    [Theory]
    [InlineData(1, false)]
    [InlineData(50, false)]
    [InlineData(50, true)]
    [InlineData(200, false)]
    [InlineData(200, true)]
    [InlineData(200, true, true)]
    public void StepFixedTick_PopulatedWorld_ReportsTiming(int players, bool spread, bool withPets = false)
    {
        if (Environment.GetEnvironmentVariable("CARBON_TICK_TIMING") != "1")
        {
            return;
        }

        Func<int, Vector2> offset = spread
            ? static i => new Vector2(i % 15, i / 15) * SpreadSpacing
            : static i => new Vector2(i % 10, i / 10) * 32f;
        using TickAllocationHarness harness = TickAllocationHarness.Create(players, offset: offset);
        MakeImmortal(harness.World);
        if (withPets)
        {
            GivePets(harness);
        }

        for (int i = 0; i < WarmupTicks; i++)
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
            $"TICK players={players} spread={spread} pets={withPets} mean={total / MeasuredTicks:F3} p50={milliseconds[MeasuredTicks / 2]:F3} p99={milliseconds[MeasuredTicks * 99 / 100]:F3} ms bytes/tick={(double)bytes / MeasuredTicks:F1}");
        output.WriteLine(line);
        if (Environment.GetEnvironmentVariable("CARBON_TICK_TIMING_FILE") is { Length: > 0 } path)
        {
            System.IO.File.AppendAllText(path, line + Environment.NewLine);
        }
    }

    // ADR-227: half the players spread over the surface and half walking into the underworld, both worlds in one tick.
    [Fact]
    public void StepFixedTick_SurfaceAndUnderworldTogether_ReportsTiming()
    {
        if (Environment.GetEnvironmentVariable("CARBON_TICK_TIMING") != "1")
        {
            return;
        }

        static Vector2 Spread(int i) => new Vector2(i % 10, i / 10) * SpreadSpacing;
        using TickAllocationHarness surface = TickAllocationHarness.Create(100, offset: Spread);
        using TickAllocationHarness below = TickAllocationHarness.Create(100, offset: Spread, underworld: true);
        MakeImmortal(surface.World);
        MakeImmortal(below.World);
        for (int i = 0; i < WarmupTicks; i++)
        {
            surface.Step();
            below.StepOnward();
        }

        double[] milliseconds = new double[MeasuredTicks];
        double total = 0d;
        for (int i = 0; i < MeasuredTicks; i++)
        {
            long start = Stopwatch.GetTimestamp();
            surface.Step();
            below.StepOnward();
            milliseconds[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            total += milliseconds[i];
        }

        Array.Sort(milliseconds);
        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"TICK surface=100 underworld=100 mean={total / MeasuredTicks:F3} p50={milliseconds[MeasuredTicks / 2]:F3} p99={milliseconds[MeasuredTicks * 99 / 100]:F3} max={milliseconds[^1]:F3} ms");
        output.WriteLine(line);
        if (Environment.GetEnvironmentVariable("CARBON_TICK_TIMING_FILE") is { Length: > 0 } path)
        {
            System.IO.File.AppendAllText(path, line + Environment.NewLine);
        }
    }

    private static void GivePets(TickAllocationHarness harness)
    {
        for (int i = 0; i < harness.Connections.Count; i++)
        {
            harness.World.Players.TryGetByConnection(harness.Connections[i], out PlayerState? state).Should().BeTrue();
            state!.Pets.TryAdd(s_species[i % s_species.Length]).Should().BeTrue();
            state.Pets.TryChoose(0).Should().BeTrue();
            state.Companion.News.Stir();
        }
    }

    // A player killed by monsters stops moving and would make the later ticks cheaper than the earlier ones.
    private static void MakeImmortal(AuthoritativeWorld world)
    {
        foreach (PlayerState state in WorldProbe.Players(world).Values)
        {
            state.IsGodMode = true;
        }
    }
}
