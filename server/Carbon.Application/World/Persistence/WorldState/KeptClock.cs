// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Data.Stores.World;
using Carbon.Maps.Days;

namespace Carbon.Application.World.Persistence.WorldState;

/// <summary>Moves one world's clock between the world and its store (ADR-200 D2).</summary>
internal sealed class KeptClock(Lock gate, WorldClockStore store, string worldId, ClockedSky sky)
{
    /// <summary>Takes up the kept clock at boot; a new world keeps the one it begins with.</summary>
    public async Task RestoreAsync(CancellationToken ct)
    {
        if (await store.LoadAsync(worldId, ct).ConfigureAwait(false) is { } kept)
        {
            lock (gate)
            {
                sky.RestoreLocked(in kept);
            }
        }
    }

    /// <summary>Stores the clock as it stands now.</summary>
    public Task SaveAsync(CancellationToken ct)
    {
        WorldClockState state;
        lock (gate)
        {
            state = sky.CaptureLocked();
        }

        return store.SaveAsync(worldId, state, ct);
    }
}
