// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Achievements;

/// <summary>The six groups of the achievements tab (ADR-108 D1).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AchievementGroup>))]
public enum AchievementGroup : byte
{
    /// <summary>Fighting monsters.</summary>
    Combat = 0,

    /// <summary>Seeing the world.</summary>
    Exploration = 1,

    /// <summary>Making things.</summary>
    Crafting = 2,

    /// <summary>Daily life.</summary>
    Life = 3,

    /// <summary>Playing with others.</summary>
    Social = 4,

    /// <summary>Hard milestones.</summary>
    Challenge = 5,

    /// <summary>The land under the mines.</summary>
    Underworld = 6,
}
