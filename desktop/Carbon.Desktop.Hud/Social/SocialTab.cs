// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Social;

/// <summary>The Social modal's primary tabs (ADR-060, ADR-066).</summary>
public enum SocialTab : byte
{
    /// <summary>The friend list and add-friend panel.</summary>
    Friends = 0,

    /// <summary>The guild overview, or the guild directory and leaderboard when not in a guild.</summary>
    Guild = 1,

    /// <summary>Pending friend invites, guild invites, and incoming guild join applications.</summary>
    Invites = 2,

    /// <summary>Server-synced list of blocked players with one-click unblock.</summary>
    Blocked = 3,
}
