// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Social.Guilds;

/// <summary>One member of a guild (ADR-060, ADR-066), as the guild keeps and saves them. A character is in at most one guild.</summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="Name">Character name.</param>
/// <param name="Rank">Rank in the guild.</param>
/// <param name="Power">Last known character power.</param>
/// <param name="ClassId">Character class id byte (<c>255</c> when unknown).</param>
/// <param name="LastOnlineUnixSeconds">Unix timestamp in seconds when last seen offline, or <c>0</c> if unknown.</param>
/// <param name="JoinedUnixSeconds">When they joined this guild.</param>
public sealed record GuildMember(
    Guid CharacterId,
    string Name,
    GuildRank Rank,
    ulong Power = CharacterPower.Floor,
    byte ClassId = 255,
    long LastOnlineUnixSeconds = 0L,
    long JoinedUnixSeconds = 0L);
