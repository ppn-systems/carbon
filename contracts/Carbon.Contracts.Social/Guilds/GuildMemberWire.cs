// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Social.Guilds;

/// <summary>One member of a guild (ADR-060, ADR-066).</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct GuildMemberWire
{
    /// <summary>Character name.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; }

    /// <summary>Rank in the guild.</summary>
    [SerializeOrder(1)]
    public GuildRank Rank { get; set; }

    /// <summary>Whether the member is online.</summary>
    [SerializeOrder(2)]
    public bool IsOnline { get; set; }

    /// <summary>Character power.</summary>
    [SerializeOrder(3)]
    public ulong Power { get; set; }

    /// <summary>Class of the character.</summary>
    [SerializeOrder(4)]
    public HeroArchetypeClass ClassId { get; set; }

    /// <summary>When an offline member was last online; 0 when online or unknown.</summary>
    [SerializeOrder(5)]
    public long LastOnlineAtUnixMs { get; set; }
}
