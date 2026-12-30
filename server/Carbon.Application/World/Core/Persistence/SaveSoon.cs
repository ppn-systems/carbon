// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Core.Persistence;

/// <summary>
/// A save of a world's rows ahead of the next flush, for what may not wait for it. It is queued once: a save not yet
/// collected takes the later callers with it.
/// </summary>
internal sealed class SaveSoon(
    Lock gate, FlushTurns turns, Func<CancellationToken, Task<List<Exception>?>> save, ILogger logger)
{
    private Task _save = Task.CompletedTask;
    private bool _queued;

    /// <summary>Gets the save that writes what has changed by now. It never faults; a failure is logged.</summary>
    public Task AskAsync()
    {
        lock (gate)
        {
            if (!_queued)
            {
                _queued = true;
                _save = Task.Run(this.SaveAsync);
            }

            return _save;
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            List<Exception>? failures = null;
            await turns.RunAsync(
                async token =>
                {
                    lock (gate)
                    {
                        _queued = false;
                    }

                    failures = await save(token).ConfigureAwait(false);
                },
                CancellationToken.None).ConfigureAwait(false);
            if (failures is not null)
            {
                this.Warn(new AggregateException(failures));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            this.Warn(ex);
        }
    }

    private void Warn(Exception failure) =>
        logger.LogWarning(failure, "A save ahead of the next flush failed; the flush retries.");
}
