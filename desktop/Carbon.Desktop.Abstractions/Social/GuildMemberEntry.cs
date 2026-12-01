// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>One guild member as the client shows them (ADR-060).</summary>
/// <param name="Name">Character name.</param>
/// <param name="Rank">Rank.</param>
/// <param name="Online">Whether the member is online.</param>
public readonly record struct GuildMemberEntry(string Name, GuildRank Rank, bool Online);
