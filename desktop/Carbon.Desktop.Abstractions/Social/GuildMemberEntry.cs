// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>One guild member as the client shows them (ADR-060, ADR-066).</summary>
/// <param name="Name">Character name.</param>
/// <param name="Rank">Rank.</param>
/// <param name="Online">Whether the member is online.</param>
/// <param name="Level">Member's last known character level.</param>
/// <param name="ClassId">Member's class id byte (<c>255</c> when unknown).</param>
/// <param name="LastOnlineUnixSeconds">Unix timestamp in seconds when last seen offline, or <c>0</c>.</param>
public readonly record struct GuildMemberEntry(
    string Name,
    GuildRank Rank,
    bool Online,
    ushort Level = 1,
    byte ClassId = 255,
    long LastOnlineUnixSeconds = 0L);
