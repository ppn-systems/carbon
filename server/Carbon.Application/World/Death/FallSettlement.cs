// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Application.World.War;

namespace Carbon.Application.World.Death;

/// <summary>Who else settles a fall, so that it is no death: a guild war, a duel, an arena. Call under the world lock.</summary>
internal sealed class FallSettlement(WarfieldService war, DuelService duels, TowerFates? tower, RiftFates? rift)
{
    /// <returns>Whether the fall was settled.</returns>
    public bool TrySettleLocked(PlayerState victim)
    {
        // ADR-097 D5: nobody dies on the guild war battlefield.
        if (victim.Bout is War.WarFighter)
        {
            war.DownLocked(victim, byEnemy: false);
            return true;
        }

        // ADR-084: a death that is not the duel's (an admin command) calls the duel off and restores first.
        duels.CancelLocked(victim);

        // ADR-031: a fall in the tower or a rift is the arena's to settle.
        if (tower is not null)
        {
            tower.DieInTowerLocked(victim);
        }
        else
        {
            rift?.DieInRiftLocked(victim);
        }

        return tower is not null || rift is not null;
    }
}
