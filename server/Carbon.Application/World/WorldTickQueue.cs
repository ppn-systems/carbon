// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;

namespace Carbon.Application.World;

/// <summary>Changes to more than one world, asked from any thread and run on the tick after the worlds have stepped.</summary>
internal sealed class WorldTickQueue
{
    private static readonly Func<Func<OpStatus>, OpStatus> s_run = static change => change();

    private readonly AnsweredQueue<Func<OpStatus>, OpStatus> _changes = new();

    /// <summary>Queues a change; the task completes once the tick has run it, or with the refusal of a closed queue.</summary>
    public Task<OpStatus> RunAsync(Func<OpStatus> change) => _changes.SubmitAsync(change).AsTask();

    /// <summary>Runs what was queued when it was called. Called by the tick.</summary>
    public void Drain() => _changes.Drain(s_run);

    /// <summary>Answers every change, waiting or later, with <paramref name="status"/> without running it (shutdown, ADR-017 D4).</summary>
    public void FailAll(OpStatus status) => _changes.Close(status);
}
