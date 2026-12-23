// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.Rift;

/// <summary>One run in one zone. Never stored: a restart ends it (ADR-106 D9). Touched only under the rift world's lock.</summary>
internal sealed class RiftRun(long partyId, int zone, int tier, RiftModifier first, RiftModifier second, RiftMember[] members)
{
    public long PartyId { get; } = partyId;

    public int Zone { get; } = zone;

    public int Tier { get; } = tier;

    public RiftModifier First { get; } = first;

    public RiftModifier Second { get; } = second;

    public RiftMember[] Members { get; } = members;

    /// <summary>Whether everyone has been brought in and the clock runs.</summary>
    public bool IsStarted { get; set; }

    /// <summary>Set when the party lapsed with an absent member's seat: the run no longer depends on it (ADR-106 D7).</summary>
    public bool OutlivedParty { get; set; }

    /// <summary>Room being fought, from 0.</summary>
    public int Room { get; set; }

    /// <summary>Tick the next room is spawned, or 0 while one is fought.</summary>
    public ulong NextRoomTick { get; set; }

    public ulong DeadlineTick { get; set; }

    public int MonstersLeft { get; set; }

    /// <summary>Places where a volatile monster died since the last step.</summary>
    public Vector2[] Blasts { get; } = new Vector2[32];

    public int BlastCount { get; set; }

    public bool Has(RiftModifier modifier) => this.First == modifier || this.Second == modifier;

    public int ActiveCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < this.Members.Length; i++)
            {
                count += this.Members[i].IsGone ? 0 : 1;
            }

            return count;
        }
    }
}
