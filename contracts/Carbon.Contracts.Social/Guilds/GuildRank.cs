// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social.Guilds;

/// <summary>A guild member's rank (ADR-060); a higher value outranks a lower one. Append only.</summary>
public enum GuildRank : byte
{
    /// <summary>Not in a guild.</summary>
    None = 0,

    /// <summary>A member: guild chat, leave.</summary>
    Member = 1,

    /// <summary>An officer: also invites and kicks members.</summary>
    Officer = 2,

    /// <summary>The leader: everything, including ranks, the lead and disbanding.</summary>
    Leader = 3,
}
