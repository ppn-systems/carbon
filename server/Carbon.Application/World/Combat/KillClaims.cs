// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.WorldBoss;

namespace Carbon.Application.World.Combat;

/// <summary>Which monsters pay through other rules than the ordinary reward. Call under the world lock.</summary>
internal sealed class KillClaims(WorldBossService worldBoss, TreasureService treasure)
{
    /// <summary>Takes a blow the event boss rules count; true when nothing else is paid for it.</summary>
    public bool TryTakeBlow(PlayerState attacker, ulong monsterNetworkId, float damage) =>
        worldBoss.TryRecordBlowLocked(attacker, monsterNetworkId, damage);

    /// <summary>Gets whether hurting the monster pays nothing.</summary>
    public bool IsUnpaid(ulong monsterNetworkId) => treasure.IsTreasureGuardLocked(monsterNetworkId);
}
