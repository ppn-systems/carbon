// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Carbon.Application.World.Commands;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// The tick queue of the two world steps around a shared commit: a prepare command and a completion. Submits come from any
/// thread; draining and closing run under the world lock.
/// </summary>
/// <typeparam name="TTicket">The operation passed between the two sides.</typeparam>
internal sealed class HeldCommitQueue<TTicket>
    where TTicket : class
{
    private readonly WorldCommandQueue _commands = new();
    private readonly ConcurrentQueue<(TTicket Ticket, bool Committed, TaskCompletionSource Done)> _completions = new();
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly Action<TTicket, bool> _complete;
    private volatile bool _closed;

    public HeldCommitQueue(Action<TTicket> prepare, Action<TTicket, bool> complete)
    {
        _complete = complete;
        _execute = command =>
        {
            prepare((TTicket)command.Payload!);
            return new WorldMutationOutcome(OpStatus.Ok, 0);
        };
    }

    public async ValueTask<bool> PrepareAsync(WorldCommandKind kind, ulong connectionId, TTicket ticket)
    {
        WorldMutationOutcome outcome = await _commands.SubmitTargetedAsync(kind, connectionId, 0UL, ticket).ConfigureAwait(false);
        return outcome.Status == OpStatus.Ok;
    }

    public ValueTask CompleteAsync(TTicket ticket, bool committed)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (_closed)
        {
            // No more ticks: the database already holds the outcome and held records are never saved over it.
            done.SetResult();
        }
        else
        {
            _completions.Enqueue((ticket, committed, done));
        }

        return new ValueTask(done.Task);
    }

    public void DrainLocked()
    {
        while (_completions.TryDequeue(out (TTicket Ticket, bool Committed, TaskCompletionSource Done) step))
        {
            _complete(step.Ticket, step.Committed);
            step.Done.SetResult();
        }

        _commands.Drain(_execute);
    }

    /// <summary>Shutdown: refuses waiting requests and finishes waiting completions.</summary>
    public void CloseLocked()
    {
        _closed = true;
        _commands.FailAll(OpStatus.Conflict);
        this.DrainLocked();
    }
}
