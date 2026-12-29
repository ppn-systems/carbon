// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Installer.Catalog;

/// <summary>GitHub Release asset JSON entry.</summary>
public sealed class GitHubAssetEntry
{
    /// <summary>Asset filename.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Direct HTTPS download URL.</summary>
    [JsonPropertyName("browser_download_url")]
    public string BrowserDownloadUrl { get; set; } = string.Empty;

    /// <summary>GitHub REST API asset URL used when downloading Draft release assets.</summary>
    [JsonPropertyName("url")]
    public string ApiUrl { get; set; } = string.Empty;

    /// <summary>Asset size in bytes.</summary>
    [JsonPropertyName("size")]
    public long Size { get; set; }

    /// <summary>Optional GitHub-provided digest string (e.g. <c>sha256:...</c>).</summary>
    [JsonPropertyName("digest")]
    public string? Digest { get; set; }
}
