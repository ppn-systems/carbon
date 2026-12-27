// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Social.Guilds;

/// <summary>One pending application to a guild (ADR-066).</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct GuildApplicantWire
{
    /// <summary>Applicant's character name.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; }

    /// <summary>Character power.</summary>
    [SerializeOrder(1)]
    public ulong Power { get; set; }

    /// <summary>Class of the character.</summary>
    [SerializeOrder(2)]
    public HeroArchetypeClass ClassId { get; set; }

    /// <summary>Whether the applicant is online.</summary>
    [SerializeOrder(3)]
    public bool IsOnline { get; set; }

    /// <summary>When they applied.</summary>
    [SerializeOrder(4)]
    public long AppliedAtUnixMs { get; set; }
}
