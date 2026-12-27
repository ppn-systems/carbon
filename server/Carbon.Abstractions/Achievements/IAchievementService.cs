// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Achievements;

namespace Carbon.Abstractions.Achievements;

/// <summary>Answers achievement requests (ADR-108 D6).</summary>
public interface IAchievementService
{
    /// <summary>Runs one request and sends its single <c>AchievementsChangedEvent</c> reply.</summary>
    void Handle(ulong connectionId, AchievementAction action, string titleId);
}
