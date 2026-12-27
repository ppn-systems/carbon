// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Social.Guilds;

/// <summary>
/// The seats of one guild, in the order they were taken. It finds and keeps members;
/// <see cref="Guild"/> judges who may change them.
/// </summary>
internal sealed class GuildRoster
{
    private readonly List<GuildMember> _members;

    public GuildRoster(IEnumerable<GuildMember> members)
    {
        _members = [.. members];
        this.Members = _members.AsReadOnly();
    }

    public ReadOnlyCollection<GuildMember> Members { get; }

    public int Count => _members.Count;

    public GuildMember this[int seat] => _members[seat];

    /// <summary>Gets the seat of a character, -1 for one without.</summary>
    public int SeatOf(Guid characterId)
    {
        for (int i = 0; i < _members.Count; i++)
        {
            if (_members[i].CharacterId == characterId)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Gets the first seat of that name, ignoring case, -1 without one.</summary>
    public int SeatOf(string name)
    {
        for (int i = 0; i < _members.Count; i++)
        {
            if (string.Equals(_members[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    public void Add(GuildMember member) => _members.Add(member);

    public void Remove(int seat) => _members.RemoveAt(seat);

    public void Replace(int seat, GuildMember member) => _members[seat] = member;

    public void Rank(int seat, GuildRank rank) => _members[seat] = _members[seat] with { Rank = rank };
}
