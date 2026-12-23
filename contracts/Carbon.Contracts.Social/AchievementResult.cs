// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>Outcome carried by <see cref="S2C.AchievementStatus"/>.</summary>
public enum AchievementResult : byte
{
    /// <summary>The state is current.</summary>
    Ok = 0,

    /// <summary>The title is unknown or not earned; nothing changed.</summary>
    NotEarned = 1,

    /// <summary>The saved progress is not loaded yet; ask again.</summary>
    NotReady = 2,
}
