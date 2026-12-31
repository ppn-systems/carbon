// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Core.Persistence;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Treasure.Hunts;

/// <summary>Writes the pending hunt rows, outside the world lock, in the world's save turn.</summary>
internal sealed class HuntFlush(Lock gate, FlushTurns turns, TreasureHuntLedger ledger, ILogger logger)
{
    public async Task FlushAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await turns.RunAsync(this.WriteAsync, ct).ConfigureAwait(false);
    }

    /// <summary>Gets the flush started by the latest won hunt; the earlier ones may still be running (tests).</summary>
    public Task Started { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Flushes on the thread pool, so that a won treasure drops soon. A failure is logged. Call under the world lock.
    /// </summary>
    public void Start() => this.Started = Task.Run(this.FlushSafeAsync);

    private Task WriteAsync(CancellationToken ct)
    {
        TreasureHuntLedger.Batch batch;
        lock (gate)
        {
            batch = ledger.CollectLocked();
        }

        return ledger.SaveAsync(batch, ct);
    }

    private async Task FlushSafeAsync()
    {
        try
        {
            await this.FlushAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogWarning(ex, "Saving a won treasure hunt failed; the next flush retries before it pays.");
        }
    }
}
