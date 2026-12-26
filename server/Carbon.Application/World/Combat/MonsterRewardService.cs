// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;

namespace Carbon.Application.World.Combat;

/// <summary>What hurting and killing a monster pays: experience, loot, pet growth, bounties and credit.</summary>
internal sealed class MonsterRewardService
{
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly KillClaims _claims;
    private readonly KillPower _killPower;
    private readonly KillLoot _loot;
    private readonly KillAnnouncement _announcement;
    private readonly KillCredit _credit;
    private readonly PartyNearby _nearby;
    private readonly PetAttention _petAttention;
    private readonly TameClaims _tameClaims;
    private readonly PetGrowth _petGrowth;
    private readonly bool _isArenaWorld;

    /// <summary>Initializes a new instance of the <see cref="MonsterRewardService"/> class.</summary>
    public MonsterRewardService(
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        KillClaims claims,
        KillPower killPower,
        KillLoot loot,
        KillAnnouncement announcement,
        KillCredit credit,
        PartyNearby nearby,
        PetAttention petAttention,
        TameClaims tameClaims,
        PetGrowth petGrowth,
        bool isArenaWorld)
    {
        _actorsByNetworkId = actorsByNetworkId;
        _claims = claims;
        _killPower = killPower;
        _loot = loot;
        _announcement = announcement;
        _credit = credit;
        _nearby = nearby;
        _petAttention = petAttention;
        _tameClaims = tameClaims;
        _petGrowth = petGrowth;
        _isArenaWorld = isArenaWorld;
    }

    /// <summary>Grants per-hit experience from the monster's finite pool without paying again on the kill.</summary>
    public void OnDamaged(PlayerState attacker, ulong monsterNetworkId, float effectiveDamage, bool isKilled)
    {
        if (_isArenaWorld)
        {
            return;
        }

        // The pet fights what its owner strikes, the event boss included.
        _petAttention.NoteBlowLocked(attacker, monsterNetworkId);
        if (_claims.TryTakeBlow(attacker, monsterNetworkId, effectiveDamage))
        {
            return;
        }

        if (!_actorsByNetworkId.TryGetValue(monsterNetworkId, out NpcActorProfile meta) ||
            meta.Kind != EntityKind.Monster ||
            _claims.IsUnpaid(monsterNetworkId))
        {
            return;
        }

        meta = _tameClaims.NoteDamageLocked(attacker, monsterNetworkId, meta, effectiveDamage);

        _killPower.GrantHitLocked(attacker, monsterNetworkId, in meta, effectiveDamage, isKilled);
    }

    /// <summary>Pays the death of a monster to the player credited with it: loot, experience and credit.</summary>
    public void Pay(PlayerState attacker, ulong monsterNetworkId, in NpcActorProfile meta, Vector2 position)
    {
        // ADR-101 D3: the members near the monster when it dies share the drops, the reward and the kill credit.
        PartyShare share = _nearby.Collect(attacker, position);

        _loot.DropLocked(attacker, share, monsterNetworkId, in meta, position);

        _petGrowth.NoteKillLocked(attacker, meta.Level);

        _killPower.GrantRestLocked(attacker, share, in meta);

        _announcement.AnnounceLocked(attacker, meta.ArchetypeId);
        _credit.CreditLocked(attacker, share, meta.ArchetypeId);
    }
}
