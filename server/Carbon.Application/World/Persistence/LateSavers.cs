// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Persistence.WorldState;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Saves what a world keeps beside its rows: the bounty boards, the Codex and its clock. None waits for another, and a
/// failed one does not stop the next.
/// </summary>
internal sealed class LateSavers(BountyProgressBook? bounties, CodexSaver codex, KeptClock clock)
{
    /// <returns>The failures so far, with those of these stores added.</returns>
    public async Task<List<Exception>?> SaveAsync(List<Exception>? failures, CancellationToken ct)
    {
        if (bounties is not null)
        {
            try
            {
                await bounties.Writer.FlushAsync(only: null, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                (failures ??= []).Add(ex);
            }
        }

        try
        {
            await codex.FlushDirtyAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        try
        {
            await clock.SaveAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            (failures ??= []).Add(ex);
        }

        return failures;
    }
}
