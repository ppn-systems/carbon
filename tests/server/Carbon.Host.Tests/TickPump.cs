// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>Ticks a world until a request that needs it is answered.</summary>
internal static class TickPump
{
    /// <summary>
    /// Steps until <paramref name="pending"/> completes. A command can run one world operation per target, each queued only
    /// after the pool resumed it from the last, so no fixed number of ticks is enough. An unanswered one fails.
    /// </summary>
    public static async Task<TResult> AnswerAsync<TResult>(Task<TResult> pending, Action step)
    {
        await Eventually.UntilAsync(() => pending.IsCompleted, "the ticked world must answer the request", step, pauseMilliseconds: 5).ConfigureAwait(true);
        return await pending.ConfigureAwait(true);
    }
}
