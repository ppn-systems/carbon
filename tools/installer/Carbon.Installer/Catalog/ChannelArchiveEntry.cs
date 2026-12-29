// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Installer.Catalog;

/// <summary>JSON entry describing a platform-specific downloadable archive in a channel manifest.</summary>
public sealed class ChannelArchiveEntry
{
    /// <summary>HTTPS download URL for the archive.</summary>
    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    /// <summary>Lowercase hex SHA-256 checksum of the archive.</summary>
    [JsonPropertyName("sha256")]
    public string Sha256 { get; set; } = string.Empty;

    /// <summary>Expected archive size in bytes.</summary>
    [JsonPropertyName("sizeBytes")]
    public long SizeBytes { get; set; }

    /// <summary>Archive file name.</summary>
    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;
}
