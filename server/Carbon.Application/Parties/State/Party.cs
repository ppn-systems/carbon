// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Progression.Rewards;

namespace Carbon.Application.Parties.State;

/// <summary>A party: seats in join order, a leader and a turn for loot. It has no gate of its own.</summary>
internal sealed class Party(long id, Guid leaderId)
{
    private readonly List<PartySeat> _seats = new(PartyRewardSplit.MaxMembers);
    private int _lootTurn;

    public long Id { get; } = id;

    public Guid LeaderId { get; private set; } = leaderId;

    public IReadOnlyList<PartySeat> Seats => _seats;

    public bool IsFull => _seats.Count >= PartyRewardSplit.MaxMembers;

    /// <summary>A party of one is no party.</summary>
    public bool IsTooSmall => _seats.Count < 2;

    public void Add(PartySeat seat) => _seats.Add(seat);

    public int IndexOf(Guid characterId)
    {
        for (int i = 0; i < _seats.Count; i++)
        {
            if (_seats[i].CharacterId == characterId)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The seat of <paramref name="characterId"/>, who is a member.</summary>
    public PartySeat SeatOf(Guid characterId) => _seats[this.IndexOf(characterId)];

    public int IndexOfName(string name)
    {
        for (int i = 0; i < _seats.Count; i++)
        {
            if (string.Equals(_seats[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    public void RemoveAt(int index) => _seats.RemoveAt(index);

    public void Clear() => _seats.Clear();

    public void Promote(Guid characterId) => this.LeaderId = characterId;

    /// <summary>
    /// When <paramref name="gone"/> led, hands the lead to the earliest to join. False when the leader stays.
    /// </summary>
    public bool TrySucceed(Guid gone)
    {
        if (this.LeaderId != gone)
        {
            return false;
        }

        this.LeaderId = _seats[0].CharacterId;
        return true;
    }

    /// <summary>The turn of the next item drop: grows by one per call.</summary>
    public int TakeLootTurn()
    {
        int turn = _lootTurn;
        _lootTurn = turn == int.MaxValue ? 0 : turn + 1;
        return turn;
    }
}
