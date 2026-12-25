// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.WorldChat;

namespace Carbon.Application.World.Rift;

/// <summary>Pays what rifts owe to the players of this world. Call under the world lock.</summary>
internal sealed class RiftPayoutStep(
    WorldTraits traits,
    RiftPayouts payouts,
    PlayerRegistry players,
    BagLocks bagLocks,
    CharacterChanges changes,
    WorldChatService chat,
    OutboundTickBuffer outbound)
{
    /// <summary>Pays what is due at <paramref name="tick"/>.</summary>
    public void StepLocked(ulong tick)
    {
        // An arena or a battlefield does not keep a wallet, as for the event boss's shares.
        if (!traits.IsArena && !traits.IsWar)
        {
            payouts.PayLocked(players, bagLocks, changes, chat, outbound, tick);
        }
    }
}
