// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social.Parties;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Progression.Rewards;

namespace Carbon.Application.World.Parties;

/// <summary>
/// The members who share one hit, kill or pickup, in join order. One instance per world, refilled under its lock.
/// </summary>
internal sealed class PartyShare(Late<IPartyRoster> roster)
{
    private readonly PlayerState[] _members = new PlayerState[PartyRewardSplit.MaxMembers];

    public IPartyRoster? Roster => roster.OrNull;

    public int Count { get; private set; }

    public PlayerState this[int index] => _members[index];

    public void Clear()
    {
        System.Array.Clear(_members);
        this.Count = 0;
    }

    public void Add(PlayerState member) => _members[this.Count++] = member;

    /// <summary>Gets whether anyone but <paramref name="killer"/> alone is rewarded.</summary>
    public bool IsShared(PlayerState killer) => this.Count > 1 || (this.Count == 1 && _members[0] != killer);

    /// <summary>Whose turn the next item drop is; <paramref name="killer"/> when nothing is shared.</summary>
    public PlayerState NextLootOwner(PlayerState killer) =>
        !this.IsShared(killer) || this.Roster is null ? killer : _members[this.Roster.TakeLootTurn(killer.Session.CharacterId) % this.Count];
}
