// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Combat;

/// <summary>How a party shares what a monster is worth. Call under the world lock.</summary>
internal sealed class KillSharing(PartyRewards parties)
{
    /// <summary>Gets the party members near <paramref name="centre"/> who share with <paramref name="actor"/>.</summary>
    public PartyShare Collect(PlayerState actor, Vector2 centre) => parties.CollectPartyShareLocked(actor, centre);

    /// <summary>Splits experience between the members of the share.</summary>
    public void Grant(PartyShare share, ulong basePoints, ushort monsterLevel) =>
        parties.GrantPartyRewardLocked(share, basePoints, monsterLevel);
}
