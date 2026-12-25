// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.WorldBoss;

namespace Carbon.Application.World.Combat;

/// <summary>Which monsters pay through other rules than the ordinary reward. Call under the world lock.</summary>
internal sealed class KillClaims(PetService pets, WorldBossService worldBoss, TreasureService treasure, RiftService rift)
{
    /// <summary>A player struck a monster, so the player's pet knows whom to fight.</summary>
    public void NoteBlow(PlayerState attacker, ulong monsterNetworkId) => pets.NotePetOwnerTargetLocked(attacker, monsterNetworkId);

    /// <summary>Takes a blow the event boss rules count; true when nothing else is paid for it.</summary>
    public bool TryTakeBlow(PlayerState attacker, ulong monsterNetworkId, float damage) =>
        worldBoss.TryRecordBlowLocked(attacker, monsterNetworkId, damage);

    /// <summary>Gets whether hurting the monster pays nothing.</summary>
    public bool IsUnpaid(ulong monsterNetworkId) => treasure.IsTreasureGuardLocked(monsterNetworkId);

    /// <summary>Takes the kill of a treasure guard, which pays nothing.</summary>
    public bool TryTakeKill(ulong monsterNetworkId) => treasure.TryTakeKilledGuardLocked(monsterNetworkId);

    /// <summary>Takes the kill of the event boss, which pays through its own path.</summary>
    public bool TryTakeBossKill(ulong monsterNetworkId) => worldBoss.TryTakeKilledLocked(monsterNetworkId);

    /// <summary>Counts a kill in an arena, which pays nothing.</summary>
    public void ArenaKill(Vector2 position) => rift.OnRiftMonsterKilledLocked(position);
}
