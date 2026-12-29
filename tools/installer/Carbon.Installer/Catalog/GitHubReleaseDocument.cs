// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Installer.Catalog;

/// <summary>GitHub Release JSON document.</summary>
public sealed class GitHubReleaseDocument
{
    /// <summary>Release tag name.</summary>
    [JsonPropertyName("tag_name")]
    public string TagName { get; set; } = string.Empty;

    /// <summary>Human-readable release title.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Whether the release is a draft.</summary>
    [JsonPropertyName("draft")]
    public bool Draft { get; set; }

    /// <summary>Whether the release is marked prerelease.</summary>
    [JsonPropertyName("prerelease")]
    public bool Prerelease { get; set; }

    /// <summary>HTML release notes URL.</summary>
    [JsonPropertyName("html_url")]
    public string HtmlUrl { get; set; } = string.Empty;

    /// <summary>Assets attached to the release.</summary>
    [JsonPropertyName("assets")]
    public List<GitHubAssetEntry> Assets { get; set; } = [];
}
