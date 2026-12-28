// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Installer.Catalog;

[JsonSerializable(typeof(GitHubReleaseDocument[]))]
internal sealed partial class GitHubReleaseJsonContext : JsonSerializerContext
{
}
