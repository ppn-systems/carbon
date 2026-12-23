// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Achievements;

/// <summary>One achievement of <c>achievements.json</c>.</summary>
public sealed record AchievementDefinition
{
    /// <summary>Gets the stable id (locale key <c>achievement.&lt;id&gt;</c>).</summary>
    public string Id { get; init => field = value ?? string.Empty; } = string.Empty;

    /// <summary>Gets the group it is listed under.</summary>
    public AchievementGroup Group { get; init; }

    /// <summary>Gets what it counts.</summary>
    public AchievementCounter Counter { get; init; }

    /// <summary>Gets the count that earns it.</summary>
    public uint Goal { get; init; }

    /// <summary>Gets the id of the title it grants; empty when it grants none.</summary>
    public string Title { get; init => field = value ?? string.Empty; } = string.Empty;

    /// <summary>Gets whether earning it is announced to the guild (ADR-108 D5).</summary>
    public bool Rare { get; init; }
}
