// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.WorldChat;

namespace Carbon.Application.World.Rift.Rewards;

/// <summary>Pays what rifts owe to the players of this world. Call under the world lock.</summary>
internal sealed class RiftPayoutStep(
    WorldTraits traits,
    RiftPayouts payouts,
    PlayerRegistry players,
    BagLocks bagLocks,
    ICharacterChanges changes,
    WorldChatService chat,
    RewardDelivery delivery)
{
    /// <summary>Pays what is due.</summary>
    public void StepLocked()
    {
        // An arena or a battlefield does not keep a wallet, as for the event boss's shares.
        if (!traits.IsArena && !traits.IsWar)
        {
            payouts.PayLocked(players, bagLocks, changes, chat, delivery);
        }
    }
}
