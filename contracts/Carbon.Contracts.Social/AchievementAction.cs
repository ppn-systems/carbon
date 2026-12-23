// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>What an <see cref="C2S.AchievementCommand"/> asks (ADR-108 D6).</summary>
public enum AchievementAction : byte
{
    /// <summary>Send my progress again.</summary>
    Refresh = 0,

    /// <summary>Show the named title, or none when the title id is empty.</summary>
    SelectTitle = 1,
}
