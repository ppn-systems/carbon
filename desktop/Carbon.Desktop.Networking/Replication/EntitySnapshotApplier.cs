// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Networking.Core.Entities;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Applies delta batches to the figures in view (and the local player's health, which
/// rides in the same batch). The caller holds the world lock.
/// </summary>
internal static class EntitySnapshotApplier
{
    /// <summary>Applies every row of a delta batch: the local player's row sets its health, others update known remotes.</summary>
    /// <param name="pkt">The batch.</param>
    /// <param name="snapshotTime">The batch's server time in seconds.</param>
    /// <param name="localNetworkId">The local player's network id.</param>
    /// <param name="local">The local player's state; <see langword="null"/> when the batch is too old to say anything of it.</param>
    /// <param name="roster">Who is here; unknown ids are skipped.</param>
    public static void ApplyDeltaBatch(
        EntityDeltaBatchEvent pkt,
        double snapshotTime,
        ulong localNetworkId,
        HeroVitals? local,
        EntityRoster roster)
    {
        ReadOnlySpan<ulong> networkIds = pkt.NetworkIds.Span;
        ReadOnlySpan<float> healths = pkt.CurrentHealths.Span;
        int count = networkIds.Length;
        for (int i = 0; i < count; i++)
        {
            ulong netId = networkIds[i];
            if (netId == localNetworkId)
            {
                if (local is not null && i < healths.Length)
                {
                    local.Health = healths[i];
                }

                continue;
            }

            if (roster.TryGet(netId, out RemoteEntityState? state))
            {
                state.ApplyDelta(pkt, i, snapshotTime);
            }
        }
    }
}
