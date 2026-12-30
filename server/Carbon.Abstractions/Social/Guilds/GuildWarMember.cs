// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>An online guild member as the guild war sees them (ADR-097).</summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="ConnectionId">Logical connection.</param>
/// <param name="GuildId">Guild.</param>
/// <param name="Rank">Rank in the guild.</param>
/// <param name="JoinedUnixSeconds">When they joined the guild.</param>
public readonly record struct GuildWarMember(Guid CharacterId, ulong ConnectionId, Guid GuildId, GuildRank Rank, long JoinedUnixSeconds);
