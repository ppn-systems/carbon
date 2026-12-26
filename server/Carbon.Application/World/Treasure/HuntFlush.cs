// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Treasure;

/// <summary>Writes the pending hunt rows, outside the world lock.</summary>
internal sealed class HuntFlush(Lock gate, TreasureHuntLedger ledger, ILogger logger)
{
    public async Task FlushAsync(CancellationToken ct)
    {
        await ledger.EnterAsync(ct).ConfigureAwait(false);
        try
        {
            TreasureHuntLedger.Batch batch;
            lock (gate)
            {
                batch = ledger.CollectLocked();
            }

            await ledger.SaveAsync(batch, ct).ConfigureAwait(false);
        }
        finally
        {
            ledger.Exit();
        }
    }

    /// <summary>Gets the flush started by the latest won hunt; the earlier ones may still be running (tests).</summary>
    public Task Started { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Flushes on the thread pool, so that a won treasure drops soon. A failure is logged. Call under the world lock.
    /// </summary>
    public void Start() => this.Started = Task.Run(this.FlushSafeAsync);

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
