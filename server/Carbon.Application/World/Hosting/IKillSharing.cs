// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>How a party and a taming player share what a monster is worth. Call under the world lock.</summary>
internal interface IKillSharing
{
    /// <summary>Notes damage that counts toward taming, and returns the profile with it.</summary>
    NpcActorProfile NoteTameDamage(PlayerState attacker, ulong monsterNetworkId, NpcActorProfile meta, float damage);

    /// <summary>Gets the party members near <paramref name="centre"/> who share with <paramref name="actor"/>.</summary>
    PartyShare Collect(PlayerState actor, Vector2 centre);

    /// <summary>Splits experience between the members of the share.</summary>
    void Grant(PartyShare share, ulong basePoints, ushort monsterLevel);
}
