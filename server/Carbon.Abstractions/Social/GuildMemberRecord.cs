// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;

namespace Carbon.Abstractions.Social;

/// <summary>One saved guild member (ADR-060, ADR-066). A character is in at most one guild.</summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="Name">Character name.</param>
/// <param name="Rank">Rank in the guild.</param>
/// <param name="Level">Last known character level.</param>
/// <param name="ClassId">Character class id byte (<c>255</c> when unknown).</param>
/// <param name="LastOnlineUnixSeconds">Unix timestamp in seconds when last seen offline, or <c>0</c> if unknown.</param>
public sealed record GuildMemberRecord(
    Guid CharacterId,
    string Name,
    GuildRank Rank,
    ushort Level = 1,
    byte ClassId = 255,
    long LastOnlineUnixSeconds = 0L);
