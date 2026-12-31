// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Adventures.Defence;

namespace Carbon.Application.World.Defence;

/// <summary>
/// What players are told about raids (ADR-096): the refusal or return of a horn to its blower, and the state of a battle to the
/// blower and the defenders. Call under the world lock.
/// </summary>
internal sealed class RaidStatus(OutboundTickBuffer outbound, PlayerRegistry players, RaidDefenders defenders, GuardPosts posts)
{
    /// <summary>
    /// Tells one player a phase of a post with no battle to show: why a horn did nothing, or that an owed horn is back.
    /// </summary>
    public void Tell(ulong connectionId, DefencePhase phase, int tileX, int tileY, ushort seconds = 0) =>
        outbound.Pending.DefenceStatuses.Add(new(connectionId, new DefenceSnapshot(phase, tileX, tileY, 0, 0, 0, 0f, seconds)));

    /// <summary>Tells everyone concerned where the battle stands.</summary>
    public void Push(DefenceBattle battle, DefencePhase phase)
    {
        DefenceSnapshot status = new(
            phase,
            battle.PostX,
            battle.PostY,
            (byte)(battle.Clock.Wave + 1),
            (byte)battle.Clock.WaveCount,
            (ushort)battle.Monsters.Count,
            posts.DurabilityFraction(battle.PostX, battle.PostY),
            (ushort)battle.Clock.SecondsLeft);
        foreach (KeyValuePair<ulong, PlayerState> entry in players)
        {
            if (entry.Value.SourceCharacter.Id == battle.CharacterId ||
                defenders.IsNear(entry.Value, battle.OwnerId, battle.PostX, battle.PostY))
            {
                outbound.Pending.DefenceStatuses.Add(new(entry.Value.Session.ConnectionId, status));
            }
        }
    }
}
