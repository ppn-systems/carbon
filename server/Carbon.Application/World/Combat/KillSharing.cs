// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Combat;

/// <summary>How a party and a taming player share what a monster is worth. Call under the world lock.</summary>
internal sealed class KillSharing(PetService pets, PartyRewards parties)
{
    /// <summary>Notes damage that counts toward taming, and returns the profile with it.</summary>
    public NpcActorProfile NoteTameDamage(PlayerState attacker, ulong monsterNetworkId, NpcActorProfile meta, float damage) =>
        pets.NoteTameDamageLocked(attacker, monsterNetworkId, meta, damage);

    /// <summary>Gets the party members near <paramref name="centre"/> who share with <paramref name="actor"/>.</summary>
    public PartyShare Collect(PlayerState actor, Vector2 centre) => parties.CollectPartyShareLocked(actor, centre);

    /// <summary>Splits experience between the members of the share.</summary>
    public void Grant(PartyShare share, ulong basePoints, ushort monsterLevel) =>
        parties.GrantPartyRewardLocked(share, basePoints, monsterLevel);
}
