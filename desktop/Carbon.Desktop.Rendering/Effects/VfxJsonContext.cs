// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Desktop.Rendering.Effects;

[JsonSerializable(typeof(VfxManifest))]
internal sealed partial class VfxJsonContext : JsonSerializerContext
{
}
