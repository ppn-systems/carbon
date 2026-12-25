// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Social.Guilds;

/// <summary>Why an application to a guild is not filed.</summary>
public enum GuildApplicationRefusal : byte
{
    /// <summary>It may be filed.</summary>
    None = 0,

    /// <summary>The player has applied to this guild already.</summary>
    AlreadyApplied = 1,

    /// <summary>The player has as many open applications as one may have.</summary>
    PlayerLimit = 2,

    /// <summary>The guild holds as many applications as one may hold.</summary>
    GuildLimit = 3,
}
