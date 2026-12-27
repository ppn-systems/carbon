// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Social.Guilds;

/// <summary>The guild tag one character shows.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct GuildTagWire
{
    /// <summary>Character name.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; }

    /// <summary>Guild tag; empty clears it.</summary>
    [SerializeOrder(1)]
    public string Tag { get; set; }
}
