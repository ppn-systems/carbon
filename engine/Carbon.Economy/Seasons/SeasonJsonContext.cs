// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Carbon.Economy.Seasons;

/// <summary>Native-AOT source-generated JSON metadata for <c>seasons.json</c> and <c>festival.json</c>.</summary>
[JsonSourceGenerationOptions(RespectNullableAnnotations = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(SeasonCalendarDocument))]
[JsonSerializable(typeof(FestivalDocument))]
internal sealed partial class SeasonJsonContext : JsonSerializerContext
{
}
