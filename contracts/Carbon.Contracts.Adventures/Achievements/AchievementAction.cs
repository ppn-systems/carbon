// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Achievements.C2S;

namespace Carbon.Contracts.Adventures.Achievements;

/// <summary>What an <see cref="AchievementCommand"/> asks (ADR-108 D6).</summary>
public enum AchievementAction : byte
{
    /// <summary>Send my progress again.</summary>
    Refresh = 0,

    /// <summary>Show the named title, or none when the title id is empty.</summary>
    SelectTitle = 1,
}
