// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Items.Rift;

namespace Carbon.Desktop.Hud.Activities.Rift;

/// <summary>
/// Who would go into a rift opened now, read from the party the client already knows (ADR-189 D1): the hero alone, or the
/// leader and the members in the hero's world. The server still decides. Reading it again allocates nothing.
/// </summary>
internal sealed class RiftCompany
{
    /// <summary>Most members listed: a whole party.</summary>
    public const int Capacity = RiftWindowLayout.MemberRows;

    private readonly string[] _names = new string[Capacity];
    private int _leader = -1;

    /// <summary>Gets how many are listed.</summary>
    public int Count { get; private set; }

    /// <summary>Gets whether the hero may open: in no party, or its leader.</summary>
    public bool MayOpen { get; private set; } = true;

    /// <summary>Gets whether the hero would open it for themselves alone.</summary>
    public bool IsAlone => this.MayOpen && this.Count == 1;

    /// <summary>The name in place <paramref name="index"/>.</summary>
    public string Name(int index) => _names[index];

    /// <summary>Gets whether the one in place <paramref name="index"/> leads the party.</summary>
    public bool IsLeader(int index) => index == _leader;

    /// <summary>Reads who would go: the leader first, then the others in <paramref name="worldId"/>.</summary>
    /// <param name="party">The hero's party, or <see langword="null"/>.</param>
    /// <param name="hero">The hero's name.</param>
    /// <param name="worldId">The world the hero stands in.</param>
    public void Read(PartyView? party, string hero, string worldId)
    {
        this.Count = 0;
        _leader = -1;
        this.MayOpen = RiftGroup.MayOpen(party is not null, party?.IsLeader == true);
        if (party is null)
        {
            _names[this.Count++] = hero;
            return;
        }

        if (this.Add(party, party.LeaderIndex, worldId))
        {
            _leader = 0;
        }

        for (int i = 0; i < party.Members.Count; i++)
        {
            if (i != party.LeaderIndex)
            {
                _ = this.Add(party, i, worldId);
            }
        }
    }

    private bool Add(PartyView party, int index, string worldId)
    {
        if (this.Count >= Capacity || index < 0 || index >= party.Members.Count)
        {
            return false;
        }

        PartyMemberView member = party.Members[index];
        if (index != party.SelfIndex && !(member.Online && string.Equals(member.WorldId, worldId, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        _names[this.Count++] = member.Name;
        return true;
    }
}
