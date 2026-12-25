// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Carbon.Maps.Weather;

/// <summary>Native-AOT source-generated JSON metadata for <c>weather.json</c>.</summary>
[JsonSourceGenerationOptions(
    RespectNullableAnnotations = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(WeatherDocument))]
internal sealed partial class WeatherJsonContext : JsonSerializerContext;
