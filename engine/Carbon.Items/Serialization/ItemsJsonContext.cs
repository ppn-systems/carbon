// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Items.LuckyWheel;
using Carbon.Items.Repair;
using Carbon.Items.Enchanting.Config;
using Carbon.Items.Sets.Config;
using Carbon.Items.Sockets.Config;

namespace Carbon.Items.Serialization;

/// <summary>
/// Native-AOT source-generated JSON metadata for item, recipe, enhancement, enchanting, repair, and Lucky Wheel config documents.
/// Unknown properties are rejected so config typos fail loudly at load time.
/// </summary>
[JsonSourceGenerationOptions(
    RespectNullableAnnotations = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ItemCatalogDocument))]
[JsonSerializable(typeof(RecipeCatalogDocument))]
[JsonSerializable(typeof(EnhancementDocument))]
[JsonSerializable(typeof(EnchantmentDocument))]
[JsonSerializable(typeof(RepairDocument))]
[JsonSerializable(typeof(LuckyWheelDocument))]
[JsonSerializable(typeof(ItemSetDocument))]
[JsonSerializable(typeof(GemDocument))]
public sealed partial class ItemsJsonContext : JsonSerializerContext;
