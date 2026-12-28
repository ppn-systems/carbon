// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>Native-AOT source-generated JSON metadata for <c>outposts.json</c>.</summary>
[JsonSourceGenerationOptions(
    RespectNullableAnnotations = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(OutpostDocument))]
internal sealed partial class OutpostJsonContext : JsonSerializerContext;
