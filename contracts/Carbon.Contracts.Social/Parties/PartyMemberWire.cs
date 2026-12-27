// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Social.Parties;

/// <summary>One member of a party roster.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct PartyMemberWire
{
    /// <summary>Character name.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; }

    /// <summary>Whether the member is online.</summary>
    [SerializeOrder(1)]
    public bool IsOnline { get; set; }
}
