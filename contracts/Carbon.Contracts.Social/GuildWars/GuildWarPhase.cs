// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social.GuildWars;

/// <summary>Where a guild war stands (ADR-097).</summary>
public enum GuildWarPhase : byte
{
    /// <summary>No war: the status only carries a refusal.</summary>
    None = 0,

    /// <summary>The challenge waits for an answer.</summary>
    Challenged = 1,

    /// <summary>Both guilds sign fighters up.</summary>
    SignUp = 2,

    /// <summary>The fighters are moved to the battlefield.</summary>
    Deploying = 3,

    /// <summary>The fight runs.</summary>
    Fighting = 4,

    /// <summary>The war is over.</summary>
    Ended = 5,
}
