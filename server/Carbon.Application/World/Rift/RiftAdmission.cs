// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift;

/// <summary>The way into a run and out of it, as the offers and the journeys ask for it. Takes the rift world's lock.</summary>
internal sealed class RiftAdmission(
    Lock gate,
    RiftRuns runs,
    RiftExits exits,
    PlayerRegistry players,
    WorldTables tables,
    ArenaTicks ticks,
    RiftWaves waves)
{
    /// <summary>Gets or sets how many rooms of a run empty themselves (<c>CARBON_DEBUG_RIFT_CLEAR</c>, screenshot tool).</summary>
    public byte DebugRiftClearRooms
    {
        get => waves.DebugClearRooms;
        set
        {
            lock (gate)
            {
                waves.DebugClearRooms = value;
            }
        }
    }

    /// <summary>Whether the character has a place in a run, connected or not.</summary>
    public bool HasRiftMember(Guid characterId)
    {
        lock (gate)
        {
            return runs.FindMember(characterId, out _) is not null;
        }
    }

    /// <summary>Takes a free zone for a run whose members are still on the way.</summary>
    /// <returns>The zone, or -1 when all are in use.</returns>
    public int TryReserveRift(long partyId, int tier, RiftModifier first, RiftModifier second, IReadOnlyList<(Guid Id, string Name)> members)
    {
        lock (gate)
        {
            return runs.TryReserve(partyId, tier, first, second, members);
        }
    }

    /// <summary>Starts the clock once the members have been brought in; fewer than two call the run off.</summary>
    public void BeginRift(int zone, long partyId, IReadOnlyList<Guid> arrived)
    {
        lock (gate)
        {
            // Everyone may have come and gone while the last one was being brought in: the zone is then free, or taken again.
            if (runs[zone] is not { IsStarted: false } run || run.PartyId != partyId)
            {
                return;
            }

            foreach (RiftMember member in run.Members)
            {
                bool here = false;
                for (int i = 0; i < arrived.Count; i++)
                {
                    here |= arrived[i] == member.CharacterId;
                }

                member.IsGone |= !here;
            }

            if (run.ActiveCount < RiftRules.MinMembers || tables.Economy?.Rift is not { } table)
            {
                RiftRuns.ReadConnections(run, players);
                exits.End(run, RiftEndReason.Cancelled);
                return;
            }

            run.Begin(ticks.Now, table.RunSeconds, ticks.In(1));
        }
    }

    /// <summary>Gives up the player's place; the rift step removes them on the next tick.</summary>
    public bool TryLeaveRift(ulong connectionId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                runs.FindMember(state.SourceCharacter.Id, out _) is not { } member)
            {
                return false;
            }

            member.IsLeaving = true;
            return true;
        }
    }
}
