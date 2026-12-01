// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Graphics.Audio.Catalog;

/// <summary>Source-generated (AOT-safe) serializer metadata for <see cref="AudioCatalogDocument"/>.</summary>
[JsonSourceGenerationOptions(ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(AudioCatalogDocument))]
internal sealed partial class AudioCatalogJsonContext : JsonSerializerContext;
