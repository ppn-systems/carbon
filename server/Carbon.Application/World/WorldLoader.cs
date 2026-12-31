// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.Data.Stores.World;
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
        if (bounties is not null)
        {
            await bounties.Progress.ForgetEarlierRunsAsync(ct).ConfigureAwait(false);
        }

        // The rights are one table for every world, so one world hands them over.
        BuildPermissionStore? rights = null;
        for (int i = 0; i < worlds.Count; i++)
        {
            if (worlds[i].BuildPermissionStore is { } held && !ReferenceEquals(rights, held))
            {
                rights = held;
                worlds[i].LoadBuildPermissions(await rights.LoadAllAsync(ct).ConfigureAwait(false));
            }
        }

        // The table holds the rows of every world: it is read once and each world takes its own.
        ChunkDeltaStore? store = null;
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
