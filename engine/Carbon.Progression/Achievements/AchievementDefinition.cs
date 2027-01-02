// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Achievements;

/// <summary>One achievement of <c>achievements.json</c>.</summary>
public sealed record AchievementDefinition
{
    /// <summary>Gets the stable id (locale key <c>achievement.&lt;id&gt;</c>).</summary>
    [JsonInclude]
    public string Id { get; internal set; } = string.Empty;

    /// <summary>Gets the group it is listed under.</summary>
    public AchievementGroup Group { get; init; }

    /// <summary>Gets what it counts.</summary>
    public AchievementCounter Counter { get; init; }

    /// <summary>Gets the count that earns it.</summary>
    public uint Goal { get; init; }

    /// <summary>Gets the id of the title it grants; empty when it grants none.</summary>
    [JsonInclude]
    public string Title { get; internal set; } = string.Empty;

    /// <summary>Gets whether earning it is announced to the guild (ADR-108 D5).</summary>
    public bool Rare { get; init; }

    /// <summary>Gets whether the list leaves it out until it is earned, so that it tells nothing ahead (ADR-223 D6).</summary>
    public bool Hidden { get; init; }

    /// <summary>Gets whether the list of a player who has, or has not, earned it shows it.</summary>
    public bool IsListed(bool earned) => earned || !this.Hidden;
}
