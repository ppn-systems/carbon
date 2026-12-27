// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.World.Commands;

/// <summary>
/// Requests with an answer, waiting for the tick (ADR-017). Any thread submits, the tick runs what waited when it
/// started, in arrival order, and a closed queue answers every request with its refusal, waiting or late. A request
/// that fails faults its own caller only, and no continuation runs on the thread that answers, so none runs under the
/// world lock. Submitting never takes that lock. This is the one queue of its kind.
/// </summary>
/// <param name="limit">The bound on waiting requests; <see langword="null"/> for none.</param>
internal sealed class AnsweredQueue<TRequest, TAnswer>(IWaitingLimit<TRequest, TAnswer>? limit = null)
{
    private readonly ConcurrentQueue<(TRequest Request, TaskCompletionSource<TAnswer> Completion)> _waiting = new();
    private TAnswer _refusal = default!;
    private int _closed;

    /// <summary>Gets the number of waiting requests.</summary>
    public int Count => _waiting.Count;

    /// <summary>Queues a request; the task completes once a tick has run it, or with the refusal of a closed or full queue.</summary>
    public ValueTask<TAnswer> SubmitAsync(TRequest request)
    {
        if (limit is not null && !limit.TryTake(request))
        {
            return ValueTask.FromResult(limit.WhenFull);
        }

        TaskCompletionSource<TAnswer> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiting.Enqueue((request, completion));

        // Read after the enqueue: a queue that closed meanwhile may have been emptied before this request was in it.
        if (Volatile.Read(ref _closed) != 0)
        {
            this.RefuseWaiting();
        }

        return new ValueTask<TAnswer>(completion.Task);
    }

    /// <summary>Answers each request that waited when the call began with what <paramref name="run"/> returns. Called by the tick.</summary>
    public void Drain(Func<TRequest, TAnswer> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (_waiting.IsEmpty)
        {
            return;
        }

        // The budget is taken at the start, so a flood of submissions cannot hold the tick.
        for (int left = _waiting.Count; left > 0 && _waiting.TryDequeue(out (TRequest Request, TaskCompletionSource<TAnswer> Completion) next); left--)
        {
            limit?.Release(next.Request);

            // Read after the dequeue: a request submitted to a closed queue is never run.
            if (Volatile.Read(ref _closed) != 0)
            {
                _ = next.Completion.TrySetResult(_refusal);
                continue;
            }

            try
            {
                _ = next.Completion.TrySetResult(run(next.Request));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A failing request faults only its own caller; the tick and the other requests carry on.
                _ = next.Completion.TrySetException(ex);
            }
        }
    }

    /// <summary>
    /// Closes the queue for good (shutdown, ADR-017 D4): every waiting request, and every one submitted later, is answered
    /// with <paramref name="refusal"/> without running. A second close keeps the first refusal.
    /// </summary>
    public void Close(TAnswer refusal)
    {
        if (Volatile.Read(ref _closed) == 0)
        {
            _refusal = refusal;
            _ = Interlocked.Exchange(ref _closed, 1);
        }

        this.RefuseWaiting();
    }

    private void RefuseWaiting()
    {
        while (_waiting.TryDequeue(out (TRequest Request, TaskCompletionSource<TAnswer> Completion) next))
        {
            limit?.Release(next.Request);
            _ = next.Completion.TrySetResult(_refusal);
        }
    }
}
