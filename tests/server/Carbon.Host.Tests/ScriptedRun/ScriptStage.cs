// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>Steps the worlds of a scene on the script's clock and moves its players about.</summary>
internal sealed class ScriptStage(ManualClock clock, Action tick, Func<bool>? hasWaitingWork = null, Action? answered = null)
{
    public static PlayerState State(AuthoritativeWorld world, ulong connection)
    {
        world.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    public static void Move(AuthoritativeWorld world, ulong connection, Vector2 position)
    {
        Entity entity = State(world, connection).Entity;
        world.Simulation.Entities.SetTransform(entity, world.Simulation.Entities.GetTransform(entity) with { Position = position });
    }

    public static Vector2 Position(AuthoritativeWorld world, ulong connection) =>
        world.Simulation.Entities.GetTransform(State(world, connection).Entity).Position;

    public static Vector2 Centre(int tileX, int tileY) => new((tileX + 0.5f) * 32f, (tileY + 0.5f) * 32f);

    /// <summary>Ticks, writing out after each tick what was held during it.</summary>
    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.Tick();
            answered?.Invoke();
        }
    }

    /// <summary>Runs the one tick that answers a queued command.</summary>
    public async Task<T> AnswerAsync<T>(ValueTask<T> pending)
    {
        this.Tick();
        T answer = await pending.ConfigureAwait(false);
        answered?.Invoke();
        return answer;
    }

    /// <summary>
    /// Ticks a request that the tick serves more than once. A tick runs only when the request waits for one, so the number
    /// of ticks does not follow from how fast the machine is.
    /// </summary>
    public async Task ServeAsync(Task request)
    {
        for (int i = 0; i < 100 && !request.IsCompleted; i++)
        {
            SpinWait.SpinUntil(() => request.IsCompleted || hasWaitingWork!(), TimeSpan.FromSeconds(30)).Should().BeTrue();
            if (!request.IsCompleted)
            {
                this.Tick(); // a service may still be writing: its lines go out once it is done
            }
        }

        request.IsCompleted.Should().BeTrue("the request must be answered");
        await request.ConfigureAwait(false);
        answered?.Invoke();
    }

    private void Tick()
    {
        clock.Advance(TestWorld.TickStep);
        tick();
    }
}
