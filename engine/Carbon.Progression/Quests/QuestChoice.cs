// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Quests;

/// <summary>The four choices of the story (ADR-223 D5). The names in quotes are the <c>quests.json</c> <c>choice</c> values.</summary>
public enum QuestChoice : byte
{
    /// <summary>The quest asks for no choice.</summary>
    None = 0,

    /// <summary>The first ember: to the elder, or left to the village.</summary>
    [JsonStringEnumMemberName("first_ember")]
    FirstEmber = 1,

    /// <summary>The elder's confession: kept, or told.</summary>
    [JsonStringEnumMemberName("confession")]
    Confession = 2,

    /// <summary>The four embers of the guardians: carried to the city, or given back.</summary>
    [JsonStringEnumMemberName("embers")]
    Embers = 3,

    /// <summary>The root fire: the city stays aloft, or the fire goes back to the land.</summary>
    [JsonStringEnumMemberName("root_fire")]
    RootFire = 4,
}
