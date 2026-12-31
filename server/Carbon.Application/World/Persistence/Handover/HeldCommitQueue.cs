// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>
/// The tick queue of the two world steps around a shared commit: a prepare command and a completion. Submits come from any
/// thread; draining and closing run under the world lock. Once closed, a step asked for is refused and a completion ends at
/// once (ADR-182 D5). Its completions stay apart from <see cref="AnsweredQueue{TRequest, TAnswer}"/>: at close they are run,
/// not refused, and the door lock keeps a late one out.
/// </summary>
/// <typeparam name="TTicket">The operation passed between the two sides.</typeparam>
internal sealed class HeldCommitQueue<TTicket>
    where TTicket : class
{
    private readonly WorldCommandQueue _commands = new();
    private readonly ConcurrentQueue<(TTicket Ticket, bool Committed, TaskCompletionSource Done)> _completions = new();
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly Action<TTicket, bool> _complete;

    // A submit and the closing cannot pass each other: whatever is queued is queued before the queue fails what waits.
    private readonly Lock _door = new();
    private bool _closed;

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
        ValueTask<WorldMutationOutcome> waiting;
        lock (_door)
        {
            if (_closed)
            {
                return false;
            }

            waiting = _commands.SubmitTargetedAsync(kind, connectionId, 0UL, ticket);
        }

        WorldMutationOutcome outcome = await waiting.ConfigureAwait(false);
        return outcome.Status == OpStatus.Ok;
    }

    public ValueTask CompleteAsync(TTicket ticket, bool committed)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_door)
        {
            if (_closed)
            {
                // No more ticks: the database already holds the outcome and held records are never saved over it.
                done.SetResult();
            }
            else
            {
                _completions.Enqueue((ticket, committed, done));
            }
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
        lock (_door)
        {
            _closed = true;
        }

        _commands.FailAll(OpStatus.Conflict);
        this.DrainLocked();
    }
}
