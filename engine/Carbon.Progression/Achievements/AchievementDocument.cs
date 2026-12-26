// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Achievements;

/// <summary>Root of <c>achievements.json</c> (ADR-108).</summary>
public sealed record AchievementDocument
{
    /// <summary>Gets the document version.</summary>
    public int Version { get; init; }

    /// <summary>Gets the achievements in display order.</summary>
    [JsonRequired, JsonInclude]
    public AchievementDefinition[] Achievements { get; internal set; } = [];
}
