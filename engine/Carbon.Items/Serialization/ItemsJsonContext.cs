// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.Progression;
using Carbon.Items.Races;
using Carbon.Items.Repair;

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
