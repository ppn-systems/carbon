// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Pets.Care;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Combat.Kills;

/// <summary>The order in which the death of a monster pays the player credited with it. Call under the world lock.</summary>
internal sealed class KillPay(
    PartyNearby nearby,
    KillLoot loot,
    PetGrowth petGrowth,
    KillPower killPower,
    KillAnnouncement announcement,
    KillCredit credit)
{
    /// <summary>Pays loot, experience and credit for one dead monster.</summary>
    public void Pay(PlayerState attacker, ulong monsterNetworkId, in NpcActorProfile meta, Vector2 position)
    {
        // ADR-101 D3: the members near the monster when it dies share the drops, the reward and the kill credit.
        PartyShare share = nearby.Collect(attacker, position);

        loot.DropLocked(attacker, share, monsterNetworkId, in meta, position);
        petGrowth.NoteKillLocked(attacker, meta.Level);
        killPower.GrantRestLocked(attacker, share, in meta);
        announcement.AnnounceLocked(attacker, meta.ArchetypeId);
        credit.CreditLocked(attacker, share, meta.ArchetypeId);
    }
}
