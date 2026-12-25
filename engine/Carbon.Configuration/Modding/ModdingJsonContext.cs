// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Configuration.Modding.Scripting.Model;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Source-generated Native-AOT JSON metadata for community mod manifests, toggle lists, and script rules (ADR-069).
/// </summary>
[JsonSourceGenerationOptions(
    RespectNullableAnnotations = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ModManifest))]
[JsonSerializable(typeof(ModToggleDocument))]
[JsonSerializable(typeof(ScriptDocument))]
internal sealed partial class ModdingJsonContext : JsonSerializerContext;
