// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Achievements;

/// <summary>Answers achievement requests (ADR-108 D6).</summary>
public interface IAchievementService
{
    /// <summary>Sends the player its achievement progress.</summary>
    void Refresh(ulong connectionId);

    /// <summary>Chooses the title shown beside the player's name; empty shows the realm title.</summary>
    void SelectTitle(ulong connectionId, string titleId);
}
