// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Social.Guilds;

/// <summary>One guild of the ranked directory (ADR-066).</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct GuildListingWire
{
    /// <summary>Place on the global leaderboard, from 1.</summary>
    [SerializeOrder(0)]
    public ushort Rank { get; set; }

    /// <summary>Guild name.</summary>
    [SerializeOrder(1)]
    public string Name { get; set; }

    /// <summary>Guild tag.</summary>
    [SerializeOrder(2)]
    public string Tag { get; set; }

    /// <summary>The leader.</summary>
    [SerializeOrder(3)]
    public string LeaderName { get; set; }

    /// <summary>Members.</summary>
    [SerializeOrder(4)]
    public byte MemberCount { get; set; }

    /// <summary>Members online.</summary>
    [SerializeOrder(5)]
    public byte OnlineCount { get; set; }

    /// <summary>Most members it may hold.</summary>
    [SerializeOrder(6)]
    public byte MaxMembers { get; set; }

    /// <summary>Sum of member powers.</summary>
    [SerializeOrder(7)]
    public ulong TotalPower { get; set; }

    /// <summary>Average member power.</summary>
    [SerializeOrder(8)]
    public ulong AveragePower { get; set; }

    /// <summary>When it was founded.</summary>
    [SerializeOrder(9)]
    public long CreatedAtUnixMs { get; set; }

    /// <summary>Notice of the day.</summary>
    [SerializeOrder(10)]
    public string Notice { get; set; }

    /// <summary>Renown from guild wars (ADR-097).</summary>
    [SerializeOrder(11)]
    public uint Renown { get; set; }
}
