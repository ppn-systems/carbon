// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Prediction.Remote;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Applies entity spawns and delta batches to the replicated remote entities (and the local player's health, which
/// rides in the same batch). The caller holds the world lock.
/// </summary>
internal static class EntitySnapshotApplier
{
    /// <summary>
    /// Adds or replaces a remote entity from its spawn. Only the first spawn starts the fade-in; a re-sent spawn for an
    /// entity already in view keeps its age.
    /// </summary>
    /// <param name="state">The entity built from the spawn.</param>
    /// <param name="latestServerTime">Newest server time seen, for the first interpolation snapshot.</param>
    /// <param name="remotes">Remote entities by network id.</param>
    public static void ApplySpawn(RemoteEntityState state, double latestServerTime, ConcurrentDictionary<ulong, RemoteEntityState> remotes)
    {
        _ = state.Interpolation.PushSnapshot(new TransformSnapshot(
            latestServerTime,
            state.Position,
            state.Velocity));
        if (remotes.TryGetValue(state.NetworkId, out RemoteEntityState? existing))
        {
            state.SpawnAgeSeconds = existing.SpawnAgeSeconds;
            // A spawn that is sent again restarts nothing.
            state.ArrivalSeconds = ArrivalClock.Told(existing.ArrivalSeconds, state.Rank, state.VisualEffects);
        }

        remotes[state.NetworkId] = state;
    }

    /// <summary>Applies every row of a delta batch: the local player's row sets its health, others update known remotes.</summary>
    /// <param name="pkt">The batch.</param>
    /// <param name="snapshotTime">The batch's server time in seconds.</param>
    /// <param name="localNetworkId">The local player's network id.</param>
    /// <param name="local">The local player's state.</param>
    /// <param name="remotes">Remote entities by network id; unknown ids are skipped.</param>
    public static void ApplyDeltaBatch(
        EntityDeltaBatch pkt,
        double snapshotTime,
        ulong localNetworkId,
        LocalPlayerState local,
        ConcurrentDictionary<ulong, RemoteEntityState> remotes)
    {
        ReadOnlySpan<ulong> networkIds = pkt.NetworkIds.Span;
        ReadOnlySpan<float> healths = pkt.CurrentHealths.Span;
        int count = networkIds.Length;
        for (int i = 0; i < count; i++)
        {
            ulong netId = networkIds[i];
            if (netId == localNetworkId)
            {
                if (i < healths.Length)
                {
                    local.Health = healths[i];
                }

                continue;
            }

            if (remotes.TryGetValue(netId, out RemoteEntityState? state))
            {
                state.ApplyDelta(pkt, i, snapshotTime);
            }
        }
    }
}
