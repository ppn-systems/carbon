// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Mounts;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Duels;

/// <summary>Readies a player who just became a duelist. Call under the world lock.</summary>
internal sealed class DuelReadying(BlowInterruption interruption, MountUnsaddling riders)
{
    /// <summary>A fighter stands up and drops any meal, cast and pickup: a duel allows neither consumables, fishing nor loot.</summary>
    public void ReadyLocked(PlayerState state)
    {
        interruption.InterruptLocked(state);
        state.PendingPickupLootId = 0UL;
        state.HasPendingAttack = false;
        riders.UnsaddleForDuelLocked(state);
    }
}
