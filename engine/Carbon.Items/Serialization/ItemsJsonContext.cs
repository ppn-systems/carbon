// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Items.Races;
using Carbon.Items.Repair;
using Carbon.Items.Enchanting.Config;
using Carbon.Items.Progression.Skills;
using Carbon.Items.Catalog.Actors;
using Carbon.Items.Progression.Config;

namespace Carbon.Items.Serialization;

/// <summary>
/// Native-AOT source-generated JSON metadata for item, recipe and progression config documents.
/// Unknown properties are rejected so config typos fail loudly at load time.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ItemCatalogDocument))]
[JsonSerializable(typeof(RecipeCatalogDocument))]
[JsonSerializable(typeof(EnhancementDocument))]
[JsonSerializable(typeof(EnchantmentDocument))]
[JsonSerializable(typeof(ProgressionConfig))]
[JsonSerializable(typeof(RepairDocument))]
[JsonSerializable(typeof(RaceCatalog))]
[JsonSerializable(typeof(SkillCatalogDocument))]
[JsonSerializable(typeof(NpcCatalogDocument))]
public sealed partial class ItemsJsonContext : JsonSerializerContext;
