// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Achievements;

namespace Carbon.Abstractions.Achievements;

/// <summary>Takes progress from the systems that decide it (ADR-108 D2). Thread-safe; never takes the world lock.</summary>
public interface IAchievementRecorder
{
    /// <summary>Counts <paramref name="amount"/> more of something that just happened.</summary>
    void Add(Guid characterId, AchievementCounter counter, uint amount = 1U);

    /// <summary>Raises a best value that was just reached; a lower one changes nothing.</summary>
    void Reach(Guid characterId, AchievementCounter counter, uint value);

    /// <summary>Takes a value the character already had: achievements it covers are earned without a notice.</summary>
    void Seed(Guid characterId, AchievementCounter counter, uint value);
}
