// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;

namespace Carbon.Application.World.Needs;

/// <summary>Stages the list of effects the owner is shown. Call under the world lock.</summary>
internal sealed class OwnerStatusSync(
    StatusEffectService statusEffects,
    NeedsStatusEffects needsStatuses,
    NeedsService needs,
    OwnerStatusList statusList,
    OutboundTickBuffer outbound,
    ICharacterChanges characters) : IOwnerStatusSync
{
    /// <summary>
    /// Stages the owner's status effect list when the buffer version or the derived needs conditions changed since the last
    /// send (ADR-029 D9). Only the owning connection receives it.
    /// </summary>
    public void QueueStatusEffectSyncLocked(PlayerState state)
    {
        if (!statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer))
        {
            return;
        }

        uint version = buffer.Version;
        int derived = needsStatuses.Signature(state.Entity, needs.Config);
        if (version == state.StatusSyncedVersion && derived == state.StatusSyncedDerived)
        {
            return;
        }

        // A change can add or remove a persisted effect (poison, bleeding, rested), so save the character with it.
        if (version != state.StatusSyncedVersion && state.StatusSyncedVersion != uint.MaxValue)
        {
            characters.MarkDirty(state, inventoryChanged: false);
        }

        state.StatusSyncedVersion = version;
        state.StatusSyncedDerived = derived;
        OutboundBatch pending = outbound.Pending;
        int offset = pending.StatusEntries.Count;
        statusList.Collect(state.Entity, needs.Config, pending.StatusEntries);
        pending.StatusSyncs.Add(new OutboundStatusSync(state.Session.ConnectionId, offset, pending.StatusEntries.Count - offset));
    }
}
