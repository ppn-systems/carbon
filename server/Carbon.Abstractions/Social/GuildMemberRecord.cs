// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;

namespace Carbon.Abstractions.Social;

/// <summary>One saved guild member (ADR-060). A character is in at most one guild.</summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="Name">Character name.</param>
/// <param name="Rank">Rank in the guild.</param>
public sealed record GuildMemberRecord(Guid CharacterId, string Name, GuildRank Rank);
