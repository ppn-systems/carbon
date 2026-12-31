// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat.Kills;
using Carbon.Application.World.Pets.Combat;
using Carbon.Application.World.Pets.Taming;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>Whether a hit on a monster pays, and its share of the monster's pool. Call under the world lock.</summary>
internal sealed class HitPay(
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    KillClaims claims,
    PetAttention petAttention,
    TameClaims tameClaims,
    KillPower killPower)
{
    /// <summary>Grants per-hit experience from the monster's finite pool without paying again on the kill.</summary>
    public void Pay(PlayerState attacker, ulong monsterNetworkId, float effectiveDamage, bool isKilled)
    {
        if (claims.IsArena)
        {
            return;
        }

        // The pet fights what its owner strikes, the event boss included.
        petAttention.NoteBlowLocked(attacker, monsterNetworkId);
        if (claims.TryTakeBlow(attacker, monsterNetworkId, effectiveDamage))
        {
            return;
        }

        if (!actorsByNetworkId.TryGetValue(monsterNetworkId, out NpcActorProfile meta) ||
            meta.Kind != EntityKind.Monster ||
            claims.IsUnpaid(monsterNetworkId))
        {
            return;
        }

        meta = tameClaims.NoteDamageLocked(attacker, monsterNetworkId, meta, effectiveDamage);
        killPower.GrantHitLocked(attacker, monsterNetworkId, in meta, effectiveDamage, isKilled);
    }
}
