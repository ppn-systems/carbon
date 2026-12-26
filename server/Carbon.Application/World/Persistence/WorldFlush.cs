// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Tower;
using Carbon.Application.World.War;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Persistence;

/// <summary>Writes everything of a world that is not yet saved.</summary>
internal sealed class WorldFlush(
    Lock gate, TowerLedger tower, WorldSaveService saves, BountyProgressBook? bounties, CodexSaver codex, WarfieldService warfield,
    ILogger logger)
{
    /// <remarks>
    /// Trader sales, chunk deltas and characters are saved independently: a failing store keeps its own rows dirty
    /// for the next flush, but never stops the other stores from saving in this one. The failures are rethrown at
    /// the end (one as-is, several as an <see cref="AggregateException"/>) so the host logs them.
    /// </remarks>
    public async Task FlushAsync(CancellationToken ct)
    {
        await tower.SaveTowerBestAsync(logger, ct).ConfigureAwait(false);
        List<Exception>? failures = await saves.SaveAsync(ct).ConfigureAwait(false);

        try
        {
            if (bounties is not null)
            {
                await bounties.Writer.FlushAsync(only: null, ct).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        try
        {
            await codex.FlushDirtyAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        // ADR-097: a war result being written is waited for; a failed write was logged and never faults the flush.
        Task? pendingWarSaves;
        lock (gate)
        {
            pendingWarSaves = warfield.War?.Results.Saves;
        }

        if (pendingWarSaves is { } warSaves)
        {
            await warSaves.ConfigureAwait(false);
        }

        if (failures is null)
        {
            return;
        }

        ct.ThrowIfCancellationRequested();
        if (failures.Count == 1)
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }

        throw new AggregateException("Persistence flush failed for more than one store; the failed rows stay dirty for the next flush.", failures);
    }
}
