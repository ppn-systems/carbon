// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;

namespace Carbon.LoadBots;

/// <summary>
/// Times each tick of the host's own world, from <paramref name="warmup"/> after <paramref name="hasPlayers"/> first
/// says so. Everything else passes through.
/// </summary>
internal sealed class TimedTickLoop(IWorldSimulationLoop inner, TimeSpan warmup, Func<bool> hasPlayers, TimeProvider time)
    : IWorldSimulationLoop
{
    private readonly List<double> _milliseconds = new(64 * 1024);
    private long _firstPlayer;
    private long _measureStart;
    private long _measureEnd;

    public ushort TickRate => inner.TickRate;

    public ulong CurrentTick => inner.CurrentTick;

    public void StepFixedTick()
    {
        long start = time.GetTimestamp();
        inner.StepFixedTick();
        long end = time.GetTimestamp();

        if (_firstPlayer == 0L)
        {
            _firstPlayer = hasPlayers() ? start : 0L;
        }
        else if (time.GetElapsedTime(_firstPlayer, start) >= warmup && hasPlayers())
        {
            // The last player leaving ends the measurement: an empty world's ticks would flatter it.
            _measureStart = _measureStart == 0L ? start : _measureStart;
            _measureEnd = end;
            _milliseconds.Add(time.GetElapsedTime(start, end).TotalMilliseconds);
        }
    }

    public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) => inner.FlushDirtyPersistenceAsync(ct);

    public UnsavedWorldRows CountUnsaved() => inner.CountUnsaved();

    public void FailPendingCommands() => inner.FailPendingCommands();

    public bool StopBackgroundBuilds(TimeSpan timeout) => inner.StopBackgroundBuilds(timeout);

    /// <summary>Call once the ticks have stopped.</summary>
    public TickTimes Measure() => TickTimes.From(
        _milliseconds,
        1000d / inner.TickRate,
        time.GetElapsedTime(_measureStart, _measureEnd).TotalSeconds);
}
