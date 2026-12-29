// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Installer.Catalog;

[JsonSerializable(typeof(ChannelManifestDocument))]
[JsonSerializable(typeof(ChannelArchiveEntry))]
internal sealed partial class ChannelManifestJsonContext : JsonSerializerContext
{
}
