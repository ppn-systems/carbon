// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Death;
using System.Numerics;

namespace Carbon.Application.World.Death;

/// <summary>
/// The order of a player's death (ADR-031): a killed player stays dead at 0 HP where they fell, drops part of their gold
/// and refuses every action until they ask to respawn. Call under the world lock.
/// </summary>
internal sealed class PlayerDeath(
    FallSettlement settlement,
    PlayerProtection protection,
    DeathEndings endings,
    FallenBody body,
    DeathGold gold,
    DeathNotice notice,
    ICharacterChanges characters)
{
    public void KillPlayerLocked(PlayerState victim, ulong killerNetworkId, Vector2 deathPos, DeathCause cause, ushort killerArchetype = 0)
    {
        if (victim.IsDead || settlement.TrySettleLocked(victim))
        {
            return;
        }

        protection.EndLocked(victim);
        body.LayDownLocked(victim);
        endings.EndMealAndSleepLocked(victim);
        body.LetGoLocked(victim, deathPos);
        long goldDropped = gold.DropLocked(victim, deathPos);
        notice.TellLocked(victim, killerNetworkId, cause, killerArchetype, goldDropped);
        victim.IsStatsDirty = true;
        characters.MarkDirty(victim, inventoryChanged: false);
    }
}
