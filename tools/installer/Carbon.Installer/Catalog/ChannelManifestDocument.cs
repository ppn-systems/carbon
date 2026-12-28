// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Installer.Catalog;

/// <summary>Signed JSON root document describing the latest stable Carbon release.</summary>
public sealed class ChannelManifestDocument
{
    /// <summary>Schema version (must be <c>1</c>).</summary>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Target product slug.</summary>
    [JsonPropertyName("brand")]
    public string Brand { get; set; } = string.Empty;

    /// <summary>Release channel name.</summary>
    [JsonPropertyName("channel")]
    public string Channel { get; set; } = "stable";

    /// <summary>Semantic version string.</summary>
    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    /// <summary>Minimum supported client version.</summary>
    [JsonPropertyName("minimumSupportedVersion")]
    public string MinimumSupportedVersion { get; set; } = string.Empty;

    /// <summary>UTC ISO-8601 timestamp when the manifest was published.</summary>
    [JsonPropertyName("publishedAtUtc")]
    public string PublishedAtUtc { get; set; } = string.Empty;

    /// <summary>HTTPS release notes URL.</summary>
    [JsonPropertyName("releaseNotesUrl")]
    public string ReleaseNotesUrl { get; set; } = string.Empty;

    /// <summary>Artifacts keyed by target runtime identifier (e.g. <c>win-x64</c>).</summary>
    [JsonPropertyName("artifacts")]
    public Dictionary<string, ChannelArchiveEntry> Artifacts { get; set; } = [];

    /// <summary>Optional base64-encoded ECDSA P-256 signature over the canonical JSON payload.</summary>
    [JsonPropertyName("signature")]
    public string Signature { get; set; } = string.Empty;
}
