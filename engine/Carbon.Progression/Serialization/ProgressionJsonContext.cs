// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Progression.Achievements;
using Carbon.Progression.Actors;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Carbon.Progression.Skills;

namespace Carbon.Progression.Serialization;

/// <summary>
/// Native-AOT source-generated JSON metadata for progression, race, skill, and NPC archetype config documents.
/// Unknown properties are rejected so config typos fail loudly at load time.
/// </summary>
[JsonSourceGenerationOptions(
    RespectNullableAnnotations = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ProgressionConfig))]
[JsonSerializable(typeof(RaceDocument))]
[JsonSerializable(typeof(SkillCatalogDocument))]
[JsonSerializable(typeof(NpcCatalogDocument))]
[JsonSerializable(typeof(AchievementDocument))]
[JsonSerializable(typeof(Quests.QuestCatalogDocument))]
public sealed partial class ProgressionJsonContext : JsonSerializerContext;
