// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>One guild entry in the ranked guild directory and leaderboard (ADR-066).</summary>
/// <param name="Rank">1-based global BXH leaderboard rank.</param>
/// <param name="Name">Guild name.</param>
/// <param name="Tag">Guild tag.</param>
/// <param name="LeaderName">Current guild leader name.</param>
/// <param name="MemberCount">Current number of members.</param>
/// <param name="OnlineCount">Currently online members.</param>
/// <param name="MaxMembers">Maximum member capacity.</param>
/// <param name="TotalPowers">Sum of member powers (leaderboard power).</param>
/// <param name="AveragePower">Average member power.</param>
/// <param name="CreatedUnixSeconds">Unix timestamp in seconds when founded.</param>
/// <param name="Notice">Guild notice / MOTD text.</param>
/// <param name="Renown">Renown won in guild wars (ADR-097).</param>
public readonly record struct GuildDirectoryEntry(
    ushort Rank,
    string Name,
    string Tag,
    string LeaderName,
    byte MemberCount,
    byte OnlineCount,
    byte MaxMembers,
    ulong TotalPowers,
    ulong AveragePower,
    long CreatedUnixSeconds,
    string Notice,
    uint Renown = 0U);
