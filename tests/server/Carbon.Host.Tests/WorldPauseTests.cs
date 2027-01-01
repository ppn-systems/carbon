// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Runtime.Lifecycle.Singleplayer;
using Carbon.Runtime.Lifecycle.Ticking;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>The pause of a local world (ADR-199): when the tick loop stands, and that the world stands with it.</summary>
public sealed class WorldPauseTests
{
    private const int StandStillMilliseconds = 500;

    [Fact]
    public void Next_AskedToPause_SettlesSavesOnceAndStandsUntilAskedToGoOn()
    {
        WorldPause pause = new(() => 1, () => false, NullLogger.Instance);
        pause.Next().Should().Be(TickVerdict.Step);

        pause.Request(paused: true);

        Enumerable.Range(0, 4).Select(_ => pause.Next()).Should()
            .Equal(TickVerdict.Step, TickVerdict.StepAndSave, TickVerdict.Skip, TickVerdict.Skip);

        pause.Request(paused: false);
        pause.Next().Should().Be(TickVerdict.Step);
        pause.Request(paused: true);
        pause.Next().Should().Be(TickVerdict.Step, "a new pause settles again");
    }

    [Fact]
    public void Next_WithASecondPlayerInTheWorld_GoesOn()
    {
        int players = 2;
        WorldPause pause = new(() => players, () => false, NullLogger.Instance);
        pause.Request(paused: true);

        Enumerable.Range(0, 5).Select(_ => pause.Next()).Should().OnlyContain(v => v == TickVerdict.Step);

        players = 1;
        Enumerable.Range(0, 3).Select(_ => pause.Next()).Should()
            .Equal(TickVerdict.Step, TickVerdict.StepAndSave, TickVerdict.Skip);
    }

    [Fact]
    public void Next_WhileOthersMayComeIn_GoesOnForTheOwnerAlone()
    {
        bool open = false;
        WorldPause pause = new(() => 1, () => open, NullLogger.Instance);
        pause.Request(paused: true);
        Enumerable.Range(0, 3).Select(_ => pause.Next()).Should()
            .Equal(TickVerdict.Step, TickVerdict.StepAndSave, TickVerdict.Skip);

        open = true;
        Enumerable.Range(0, 5).Select(_ => pause.Next()).Should()
            .OnlyContain(v => v == TickVerdict.Step, "a paused world runs again when its door opens");

        open = false;
        pause.Next().Should().Be(TickVerdict.Step, "it settles anew");
    }

    [Fact]
    public async Task RunAsync_APausedRiftRun_StandsStillSavedAndGoesOnAfterwards()
    {
        using RiftWorldFixture f = new();
        Hero[] heroes = f.Party("An");
        await f.StartAsync(heroes).ConfigureAwait(true);
        Entity hero = f.State(heroes[0]).Entity;
        WorldSimulation simulation = f.SimulationOf(heroes[0]);
        (Entity monster, _, _, _) = f.Monsters()[0];
        Vector2 beside = simulation.Entities.GetTransform(hero).Position + new Vector2(48f, 0f);
        simulation.Entities.SetTransform(monster, simulation.Entities.GetTransform(monster) with { Position = beside });

        WorldPause pause = new(() => f.Directory.PlayerCount, () => false, NullLogger.Instance);
        TaskCompletionSource saved = new(TaskCreationOptions.RunContinuationsAsynchronously);
        WorldTickRunner runner = new(
            f.Directory,
            NullLogger<WorldTickRunner>.Instance,
            () => { },
            flushEveryTicks: int.MaxValue,
            flushSocial: () =>
            {
                _ = saved.TrySetResult();
                return Task.CompletedTask;
            })
        { Pause = pause };
        pause.Request(paused: true);
        using CancellationTokenSource stop = new();
        Task<WorldTickStopReason> run = runner.RunAsync(stop.Token);
        await Eventually.CompletesAsync(saved.Task, "the world is saved as it pauses").ConfigureAwait(true);

        ulong tick = f.Rift.CurrentTick;
        float food = simulation.Entities.GetComponent<NeedsComponent>(hero).Food;
        float health = f.Health(heroes[0]).Current;
        List<Vector2> monsters = [.. f.Monsters().Select(m => m.Position)];
        f.Directory.CountUnsaved().Should().Be(new UnsavedWorldRows(0, 0));
        // Real time: what must not happen is a step of the runner's own timer.
        await Task.Delay(StandStillMilliseconds).ConfigureAwait(true);

        f.Rift.CurrentTick.Should().Be(tick, "a rift's deadline is counted in ticks");
        simulation.Entities.GetComponent<NeedsComponent>(hero).Food.Should().Be(food);
        f.Health(heroes[0]).Current.Should().Be(health);
        f.Monsters().Select(m => m.Position).Should().Equal(monsters);

        pause.Request(paused: false);
        await Eventually.UntilAsync(() => f.Rift.CurrentTick > tick + 30UL, "the world goes on").ConfigureAwait(true);
        await stop.CancelAsync().ConfigureAwait(true);
        (await Eventually.CompletesAsync(run, "the world runner stops").ConfigureAwait(true)).Should().Be(WorldTickStopReason.Stopped);
        simulation.Entities.GetComponent<NeedsComponent>(hero).Food.Should().BeLessThan(food);
        f.Monsters().Select(m => m.Position).Should().NotEqual(monsters, "the monster beside the hero acts again");
    }

    [Fact]
    public async Task RunAsync_ARequestSentJustBeforeThePause_IsAnswered()
    {
        using RiftWorldFixture f = new();
        Hero[] heroes = f.Party("An");
        WorldPause pause = new(() => f.Directory.PlayerCount, () => false, NullLogger.Instance);
        WorldTickRunner runner = new(f.Directory, NullLogger<WorldTickRunner>.Instance, () => { }, flushEveryTicks: null) { Pause = pause };
        using CancellationTokenSource stop = new();

        Task<RiftStatusSnapshot> answer = f.SendAsync(heroes[0], WorldAsks.Rift.Open, 1);
        pause.Request(paused: true);
        Task<WorldTickStopReason> run = runner.RunAsync(stop.Token);

        _ = await Eventually.CompletesAsync(answer, "a request that arrived before the pause is answered").ConfigureAwait(true);
        await stop.CancelAsync().ConfigureAwait(true);
        _ = await Eventually.CompletesAsync(run, "the world runner stops").ConfigureAwait(true);
    }

    [Fact]
    public async Task RunAsync_StoppedWhilePaused_SavesAndEndsAsARunningWorldDoes()
    {
        using RiftWorldFixture f = new();
        Hero[] heroes = f.Party("An");
        WorldPause pause = new(() => f.Directory.PlayerCount, () => false, NullLogger.Instance);
        TaskCompletionSource saved = new(TaskCreationOptions.RunContinuationsAsynchronously);
        WorldTickRunner runner = new(
            f.Directory,
            NullLogger<WorldTickRunner>.Instance,
            () => { },
            flushEveryTicks: int.MaxValue,
            flushSocial: () =>
            {
                _ = saved.TrySetResult();
                return Task.CompletedTask;
            })
        { Pause = pause };
        pause.Request(paused: true);
        using CancellationTokenSource stop = new();
        Task<WorldTickStopReason> run = runner.RunAsync(stop.Token);
        await Eventually.CompletesAsync(saved.Task, "the world is saved as it pauses").ConfigureAwait(true);

        // The player leaves while the world stands: only the last save can write what that changes.
        _ = f.Directory.LeaveWorld(heroes[0].Connection);
        await stop.CancelAsync().ConfigureAwait(true);

        (await Eventually.CompletesAsync(run, "the world runner stops").ConfigureAwait(true)).Should().Be(WorldTickStopReason.Stopped);
        f.Directory.CountUnsaved().Should().Be(new UnsavedWorldRows(0, 0));
    }

    [Fact]
    public async Task Host_ToldToPauseAndThenLeftByItsParent_SavesAndExitsCleanly()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-pause-");
        Dictionary<string, string> environment = new()
        {
            ["CARBON_SINGLEPLAYER"] = "1",
            ["CARBON_SINGLEPLAYER_SECRET"] = "pause-test-secret-0123456789",
        };
        try
        {
            using HostProcess host = new(directory.FullName, Path.Combine(directory.FullName, "db"), environment, "--singleplayer");
            await host.TypeAsync("PAUSE 1").ConfigureAwait(true);
            await host.WaitForAsync("asked for the world to pause").ConfigureAwait(true);

            host.CloseInput();
            await host.WaitForExitAsync().ConfigureAwait(true);

            host.ExitCode.Should().Be(0, host.Log);
            host.Log.Should().Contain("Final persistence flush completed");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
