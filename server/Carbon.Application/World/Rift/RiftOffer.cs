// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.Rift;

/// <summary>A rift offered to a party and not yet started (ADR-106 D1, D5).</summary>
internal sealed class RiftOffer(long partyId, Guid leaderId, int tier, RiftModifier first, RiftModifier second, ulong expiresTick)
{
    public long PartyId { get; } = partyId;

    public Guid LeaderId { get; } = leaderId;

    public int Tier { get; } = tier;

    public RiftModifier First { get; } = first;

    public RiftModifier Second { get; } = second;

    public ulong ExpiresTick { get; } = expiresTick;

    public List<RiftCandidate> Members { get; } = new(5);

    public int AgreedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < this.Members.Count; i++)
            {
                count += this.Members[i].AgreedOn != 0UL ? 1 : 0;
            }

            return count;
        }
    }
}
