// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Social.Friends;

/// <summary>One friend as the list shows them.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct FriendWire
{
    /// <summary>Character name.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; }

    /// <summary>Whether the friend is online.</summary>
    [SerializeOrder(1)]
    public bool IsOnline { get; set; }

    /// <summary>Character power.</summary>
    [SerializeOrder(2)]
    public ulong Power { get; set; }

    /// <summary>Class of the character.</summary>
    [SerializeOrder(3)]
    public HeroArchetypeClass ClassId { get; set; }

    /// <summary>When an offline friend was last online; 0 when online or unknown.</summary>
    [SerializeOrder(4)]
    public long LastOnlineAtUnixMs { get; set; }
}
