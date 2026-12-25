// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Maps.Farming;

/// <summary>Native-AOT source-generated JSON metadata for the farming documents.</summary>
[JsonSourceGenerationOptions(RespectNullableAnnotations = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(FarmingDocument))]
[JsonSerializable(typeof(FarmingOddsDocument))]
internal sealed partial class FarmingJsonContext : JsonSerializerContext;
