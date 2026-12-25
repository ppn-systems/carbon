// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Serialization;

/// <summary>
/// Native-AOT-safe source-generated JSON metadata for creature configuration files. Enum values are read by name,
/// unknown members are rejected so typos in config fail fast.
/// </summary>
[JsonSourceGenerationOptions(
    RespectNullableAnnotations = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(MonsterCatalogDocument))]
[JsonSerializable(typeof(SpawningConfig))]
[JsonSerializable(typeof(Carbon.Creatures.Pets.PetDocument))]
internal sealed partial class CreaturesJsonContext : JsonSerializerContext;
