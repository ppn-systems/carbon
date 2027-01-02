// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Economy.Bags;
using Carbon.Economy.Chests;
using Carbon.Economy.Config;
using Carbon.Economy.Fishing;
using Carbon.Economy.Loot;
using Carbon.Economy.LuckyWheel;
using Carbon.Economy.Rift;
using Carbon.Economy.Tower;

namespace Carbon.Economy.Serialization;

/// <summary>
/// Native-AOT source-generated JSON metadata for <c>economy.json</c>, <c>loot.json</c>, <c>lucky_wheel_odds.json</c>, <c>fishing.json</c>, <c>tower.json</c> and <c>village_chests.json</c>.
/// Unknown properties are rejected so config typos fail loudly at load time.
/// </summary>
[JsonSourceGenerationOptions(
    RespectNullableAnnotations = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(EconomyConfig))]
[JsonSerializable(typeof(LootTableDocument))]
[JsonSerializable(typeof(LuckyWheelOddsDocument))]
[JsonSerializable(typeof(FishingDocument))]
[JsonSerializable(typeof(Carbon.Economy.Treasure.TreasureDocument))]
[JsonSerializable(typeof(TowerDocument))]
[JsonSerializable(typeof(ItemBagDocument))]
[JsonSerializable(typeof(VillageChestDocument))]
[JsonSerializable(typeof(Carbon.Economy.WorldBoss.WorldBossDocument))]
[JsonSerializable(typeof(RiftDocument))]
public sealed partial class EconomyJsonContext : JsonSerializerContext;
