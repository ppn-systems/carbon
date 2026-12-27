// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social.GuildWars;

/// <summary>Who holds a guild war flag, from the receiver's side.</summary>
public enum GuildWarFlagOwner : byte
{
    /// <summary>Nobody holds it.</summary>
    Neutral = 0,

    /// <summary>The receiver's guild holds it.</summary>
    Own = 1,

    /// <summary>The other guild holds it.</summary>
    Enemy = 2,
}
