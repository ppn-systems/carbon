// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Simulation.ECS;
using Carbon.Application.World.Monsters.Stalking;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Common;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// Reports what a populated world tick costs (p50, p99, bytes) for 1, 50 and 200 players, gathered in one place or
/// spread out, for 200 spread players who each have a pet out, and for 200 split between the surface and the
/// underworld. Only that last case holds a limit. It does nothing unless <c>CARBON_TICK_TIMING=1</c> is set; see <c>docs/technical/performance.md</c>.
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

        this.Report($"TICK players={players} spread={spread} pets={withPets} {Measure(harness.Step).Line}");
    }

    /// <summary>
    /// 200 spread players, half on the surface and half walking in the underworld, both worlds stepped in one tick
    /// (ADR-227). With monsters below, its p99 is held to the 33.3 ms a tick has.
    /// </summary>
    [Fact]
    public async Task StepFixedTick_SurfaceAndUnderworld_ReportsTiming()
    {
        if (Environment.GetEnvironmentVariable("CARBON_TICK_TIMING") != "1")
        {
            return;
        }

        const int Players = 200;
        ulong ticks = 0UL;
        TickClock clock = new(TickAllocationHarness.DefaultClockStart, 30, () => ticks, TickAllocationHarness.DefaultClockTicks);
        TestSinks sinks = new();
        WorldDirectory directory = TestWorld.CreateDirectory(sinks.ToWorldSinks(), d => d with { Time = clock });
        await directory.InitializeAllFromStoreAsync();
        AuthoritativeWorld surface = directory.Worlds.Single(w => w.WorldId == "overworld");
        AuthoritativeWorld below = directory.Worlds.Single(w => w.WorldId == "underworld");
        for (int i = 0; i < Players; i++)
        {
            AuthoritativeWorld world = i % 2 == 0 ? surface : below;
            int place = i / 2;
            Vector2 position = world.DefaultSpawnWorldPosition + (new Vector2(place % 10, place / 10) * SpreadSpacing);
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), $"Bench{i}", 1, default, position.X, position.Y, 100f, 100f, 0, [],
                TickAllocationHarness.DefaultClockStart, WorldId: world.WorldId);
            directory.TryEnterWorld(1_000UL + (ulong)i, hero).Status.Should().Be(OpStatus.Ok);
        }

        MakeImmortal(surface);
        MakeImmortal(below);
        void Step()
        {
            ticks++;
            uint phase = (uint)(ticks % 120UL);
            float sign = phase < 60U ? 1f : -1f;
            float angle = (phase < 60U ? phase : 119U - phase) * 0.05f;
            for (int i = 0; i < Players; i++)
            {
                Vector2 direction = new Vector2(MathF.Cos(angle + i), MathF.Sin(angle + i)) * sign;
                directory.ResolveForConnection(1_000UL + (ulong)i).EnqueueMoveInput(1_000UL + (ulong)i, (uint)ticks, direction, sprint: false);
            }

            directory.StepFixedTick();
        }

        (double p99, string line) = Measure(Step);
        int above = WorldProbe.CreatureSystemsOf(surface).Spawner.LiveMonsterCount;
        int deep = WorldProbe.CreatureSystemsOf(below).Spawner.LiveMonsterCount;
        this.Report($"TICK worlds=surface+underworld players={Players} monsters={above}+{deep} {line}");
        above.Should().BeGreaterThan(0);
        deep.Should().BeGreaterThan(0);
        p99.Should().BeLessThan(1000d / 30d);
    }

    /// <summary>
    /// 200 players, each alone in the underworld and each followed (ADR-231). Its p99 is held to the 33.3 ms a tick has.
    /// </summary>
    [Fact]
    public async Task StepFixedTick_EveryoneAloneBelowAndFollowed_ReportsTiming()
    {
        if (Environment.GetEnvironmentVariable("CARBON_TICK_TIMING") != "1")
        {
            return;
        }

        const int Players = 200;
        ulong ticks = 0UL;
        TickClock clock = new(TickAllocationHarness.DefaultClockStart, 30, () => ticks, TickAllocationHarness.DefaultClockTicks);
        TestSinks sinks = new();
        WorldDirectory directory = TestWorld.CreateDirectory(sinks.ToWorldSinks(), d => d with { Time = clock });
        await directory.InitializeAllFromStoreAsync();
        AuthoritativeWorld below = directory.Worlds.Single(w => w.WorldId == "underworld");
        for (int i = 0; i < Players; i++)
        {
            Vector2 position = below.DefaultSpawnWorldPosition + (new Vector2(i % 15, i / 15) * SpreadSpacing);
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), $"Alone{i}", 1, default, position.X, position.Y, 100f, 100f, 0, [],
                TickAllocationHarness.DefaultClockStart, WorldId: below.WorldId);
            directory.TryEnterWorld(1_000UL + (ulong)i, hero).Status.Should().Be(OpStatus.Ok);
        }

        void Step()
        {
            ticks++;
            directory.StepFixedTick();
        }

        Step();
        MakeImmortal(below);
        StalkingStep stalking = WorldProbe.Stalking(below)!;
        int followed = 0;
        foreach (PlayerState state in WorldProbe.Players(below).Values.ToArray())
        {
            for (int tries = 0; tries < 30; tries++)
            {
                Step();
                Hunt hunt = stalking.HuntOf(state.SourceCharacter.Id) ?? Meet(stalking, state, Step);
                if (hunt.Stalker != Entity.Null)
                {
                    hunt.FollowSeconds = float.MaxValue;
                    break;
                }

                stalking.TrySend(hunt, state, ticks);
            }

            followed += stalking.StalkerOf(state.SourceCharacter.Id) != Entity.Null ? 1 : 0;
        }

        (double p99, string line) = Measure(Step);
        this.Report($"TICK worlds=underworld players={Players} followed={followed}->{stalking.Following} {line}");
        followed.Should().BeGreaterThan(Players * 9 / 10);
        p99.Should().BeLessThan(1000d / 30d);
    }

    // The step meets a player at the turn of a second.
    private static Hunt Meet(StalkingStep stalking, PlayerState state, Action step)
    {
        Hunt? hunt = null;
        while (hunt is null)
        {
            step();
            hunt = stalking.HuntOf(state.SourceCharacter.Id);
        }

        return hunt;
    }

    private static (double P99, string Line) Measure(Action step)
    {
        for (int i = 0; i < WarmupTicks; i++)
        {
            step();
        }

        double[] milliseconds = new double[MeasuredTicks];
        double total = 0d;
        AllocationWindow window = AllocationProbe.Start();
        for (int i = 0; i < MeasuredTicks; i++)
        {
            long start = Stopwatch.GetTimestamp();
            step();
            milliseconds[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            total += milliseconds[i];
        }

        long bytes = window.Stop(MeasuredTicks).Bytes;
        Array.Sort(milliseconds);
        double p99 = milliseconds[MeasuredTicks * 99 / 100];
        return (p99, string.Create(
            CultureInfo.InvariantCulture,
            $"mean={total / MeasuredTicks:F3} p50={milliseconds[MeasuredTicks / 2]:F3} p99={p99:F3} ms bytes/tick={(double)bytes / MeasuredTicks:F1}"));
    }

    private void Report(string line)
    {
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
