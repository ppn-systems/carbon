// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Economy.Config;

/// <summary>
/// Native-AOT source-generated JSON metadata for <c>crafting_fees.json</c>. Unknown properties are rejected so config
/// typos fail loudly at load time.
/// </summary>
[JsonSourceGenerationOptions(
    RespectNullableAnnotations = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(CraftingFeeConfig))]
internal sealed partial class CraftingFeeJsonContext : JsonSerializerContext;
