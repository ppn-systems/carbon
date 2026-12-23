// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>Why a guild war request was refused, or how a war ended (ADR-097).</summary>
public enum GuildWarResult : byte
{
    /// <summary>Nothing to report.</summary>
    None = 0,

    /// <summary>The player is in no guild.</summary>
    NoGuild = 1,

    /// <summary>Only a leader or officer may do this.</summary>
    NotOfficer = 2,

    /// <summary>No such guild, war or request.</summary>
    NotFound = 3,

    /// <summary>Nobody of the other guild is online.</summary>
    OpponentOffline = 4,

    /// <summary>One of the two guilds is already at war.</summary>
    Busy = 5,

    /// <summary>Every battlefield is taken.</summary>
    NoArena = 6,

    /// <summary>The player joined the guild less than 24 hours ago.</summary>
    TooNew = 7,

    /// <summary>The side already has its ten fighters.</summary>
    TeamFull = 8,

    /// <summary>The war was called off: a side had fewer than three fighters.</summary>
    NotEnough = 9,

    /// <summary>The challenge was declined.</summary>
    Declined = 10,

    /// <summary>The challenge ran out.</summary>
    Expired = 11,

    /// <summary>The war was called off and counts for nothing.</summary>
    Cancelled = 12,

    /// <summary>The receiver's guild won.</summary>
    Victory = 13,

    /// <summary>The receiver's guild lost.</summary>
    Defeat = 14,

    /// <summary>Both sides have the same score.</summary>
    Draw = 15,
}
