// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Progression.Rewards;

namespace Carbon.Application.Parties;

/// <summary>A party: seats in join order and a leader. Guarded by <see cref="PartyService"/>'s gate.</summary>
internal sealed class Party
{
    public List<PartySeat> Seats { get; } = new(PartyRewardSplit.MaxMembers);

    public long Id { get; init; }

    public Guid LeaderId { get; set; }

    public int LootTurn { get; set; }

    public int IndexOf(Guid characterId)
    {
        for (int i = 0; i < this.Seats.Count; i++)
        {
            if (this.Seats[i].CharacterId == characterId)
            {
                return i;
            }
        }

        return -1;
    }
}
