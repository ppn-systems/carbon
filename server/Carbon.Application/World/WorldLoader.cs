// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Bounties;

namespace Carbon.Application.World;

/// <summary>Takes the start of the worlds of a server from the store.</summary>
/// <param name="worlds">The worlds.</param>
/// <param name="bounties">The bounty board they share.</param>
internal sealed class WorldLoader(IReadOnlyList<AuthoritativeWorld> worlds, SharedBounties? bounties)
{
    /// <summary>Loads what every world starts with (boot, before players connect).</summary>
    public async Task LoadAsync(CancellationToken ct)
    {
        // The day counter starts again with each run (ADR-077), so the rows of an earlier run would come back when its day
        // numbers come round: none is kept but the boards that hold a contract, which waits for its hunter.
        if (bounties is not null)
        {
            await bounties.Service.Store.DeleteBeforeDayAsync(int.MaxValue, ct).ConfigureAwait(false);
        }

        // The table holds the rows of every world: it is read once and each world takes its own.
        IChunkDeltaStore? store = null;
        IReadOnlyList<ChunkDeltaRecord> rows = [];
        for (int i = 0; i < worlds.Count; i++)
        {
            if (!ReferenceEquals(store, worlds[i].ChunkDeltaStore))
            {
                store = worlds[i].ChunkDeltaStore;
                rows = await store.LoadAllAsync(ct).ConfigureAwait(false);
            }

            await worlds[i].InitializeFromStoreAsync(rows, ct).ConfigureAwait(false);
        }
    }
}
