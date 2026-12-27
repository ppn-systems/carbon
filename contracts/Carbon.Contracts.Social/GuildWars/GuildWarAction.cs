// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social.GuildWars;

/// <summary>What a player asks of a guild war (ADR-097 D8).</summary>
public enum GuildWarAction : byte
{
    /// <summary>No action.</summary>
    None = 0,

    /// <summary>A leader or officer challenges the guild with the given tag.</summary>
    Challenge = 1,

    /// <summary>A leader or officer of the challenged guild accepts.</summary>
    Accept = 2,

    /// <summary>A leader or officer of the challenged guild declines, or of the challenging guild withdraws.</summary>
    Decline = 3,

    /// <summary>A member signs up to fight.</summary>
    SignUp = 4,

    /// <summary>Withdraw from the list, or walk out of the war.</summary>
    Leave = 5,
}
