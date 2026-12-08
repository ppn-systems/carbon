// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>Ordering applied to <see cref="C2S.GuildDirectoryRequest"/> (ADR-066).</summary>
public enum GuildDirectorySort : byte
{
    /// <summary>Leaderboard rank (total member levels descending, then online count, then creation date).</summary>
    Rank = 0,

    /// <summary>Total member count descending.</summary>
    Members = 1,

    /// <summary>Currently online member count descending.</summary>
    Online = 2,

    /// <summary>Newest founded guilds first.</summary>
    Newest = 3,
}
