// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.Parties;
using Carbon.Application.World.Players;
using Carbon.Progression.Rewards;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Parties;

/// <summary>Who of a party is near a spot and alive, and so shares what happens there (ADR-101 D3). Call under the world lock.</summary>
internal sealed class PartyNearby(PlayerRegistry players, WorldSimulation simulation, PartyShare partyShare, float tileSize)
{
    /// <summary>Gets whether this world has parties at all.</summary>
    public bool HasParties => partyShare.Roster is not null;

    /// <summary>
    /// Fills the share with the party members, <paramref name="actor"/> included, alive in this world and closer than the
    /// sharing range to <paramref name="centre"/>. When nobody qualifies the share is the actor alone, who is then
    /// rewarded as a lone player (see <see cref="PartyShare.IsShared"/>). The share is the world's one, refilled by the next call.
    /// </summary>
    public PartyShare Collect(PlayerState actor, Vector2 centre)
    {
        partyShare.Clear();
        Span<PartyMemberRef> members = stackalloc PartyMemberRef[PartyRewardSplit.MaxMembers];
        int count = partyShare.Roster?.CopyMembers(actor.Session.CharacterId, members) ?? 0;
        float range = PartyRules.ShareRangeTiles * tileSize;
        for (int i = 0; i < count; i++)
        {
            PlayerState? member = actor;
            if ((members[i].CharacterId == actor.Session.CharacterId ||
                 (players.TryGetByConnection(members[i].ConnectionId, out member) &&
                  member.Session.CharacterId == members[i].CharacterId)) &&
                !member.IsDead &&
                simulation.Entities.HasTransform(member.Entity) &&
                Vector2.DistanceSquared(centre, simulation.Entities.GetTransform(member.Entity).Position) < range * range)
            {
                partyShare.Add(member);
            }
        }

        if (partyShare.Count == 0)
        {
            partyShare.Add(actor);
        }

        return partyShare;
    }
}
