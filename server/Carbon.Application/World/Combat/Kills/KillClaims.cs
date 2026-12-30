// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift.Runs;
using Carbon.Application.World.Treasure.Hunts;
using Carbon.Application.World.WorldBoss;
using Carbon.Application.World.WorldBoss.Rewards;

namespace Carbon.Application.World.Combat.Kills;

/// <summary>
/// Which monsters go by other rules than the ordinary kill, for a blow, a pulse and a death: treasure guards (ADR-088 D2),
/// the event boss (ADR-102), arena monsters (ADR-095 D5, ADR-106 D6), the warden of a crypt (ADR-126 D2) and battle
/// monsters (ADR-096 D5). Call under the world lock.
/// </summary>
/// <param name="boss">Counts what hurts the event boss.</param>
/// <param name="bossEnd">Settles the event boss's death.</param>
/// <param name="guards">Settle their own accounts.</param>
/// <param name="crypts">Told of a dead warden.</param>
/// <param name="rift">What a kill changes in a rift; only a rift world has it.</param>
/// <param name="isArena">Whether this world is an arena, where nothing is paid.</param>
internal sealed class KillClaims(
    WorldBossFight boss,
    WorldBossEnd bossEnd,
    TreasureGuards guards,
    CryptRefill crypts,
    RiftModifierEffects? rift,
    bool isArena)
{
    /// <summary>Gets whether no monster of this world pays anything.</summary>
    public bool IsArena => isArena;

    /// <summary>Takes a blow the event boss rules count; true when nothing else is paid for it.</summary>
    public bool TryTakeBlow(PlayerState attacker, ulong monsterNetworkId, float damage) =>
        boss.TryRecordBlowLocked(attacker, monsterNetworkId, damage);

    /// <summary>Takes a pulse on the event boss: it adds its damage and is no blow.</summary>
    public bool TryTakePulse(PlayerState caster, ulong monsterNetworkId, float damage) =>
        boss.TryRecordPulseLocked(caster, monsterNetworkId, damage);

    /// <summary>Gets whether hurting the monster pays nothing.</summary>
    public bool IsUnpaid(ulong monsterNetworkId) => guards.IsGuardLocked(monsterNetworkId);

    /// <summary>Takes the death of a treasure guard or of the event boss, who settle their own accounts.</summary>
    public bool TryTakeKill(ulong monsterNetworkId) =>
        guards.TryTakeKilledLocked(monsterNetworkId) || bossEnd.TryTakeKilledLocked(monsterNetworkId);

    /// <summary>Takes a death in an arena: it pays nothing and counts for nothing.</summary>
    public bool TryTakeArenaKill(Vector2 position)
    {
        if (!isArena)
        {
            return false;
        }

        rift?.MonsterKilled(position);
        return true;
    }

    /// <summary>A monster of the world died: a dead warden frees its chest to refill.</summary>
    public void Died(in NpcActorProfile meta) => crypts.OnMonsterDiedLocked(meta.ArchetypeId, meta.HomePos);

    /// <summary>Gets whether a dead monster pays nothing and counts for nothing: it fought in a battle.</summary>
    public bool PaysNoKill(in NpcActorProfile meta) => meta.IsBattleMonster;
}
