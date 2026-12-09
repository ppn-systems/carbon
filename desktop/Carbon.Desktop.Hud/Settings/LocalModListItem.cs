// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// View-model item representing a locally discovered community mod pack in <see cref="SettingsModState"/>
/// (ADR-071).
/// </summary>
public sealed class LocalModListItem
{
    /// <summary>Initializes a new local mod list item.</summary>
    public LocalModListItem(
        string id,
        string name,
        string version,
        bool isEnabled,
        bool manifestEnabled,
        bool hasAssets,
        bool hasConfig,
        bool hasScripts,
        string description = "")
    {
        this.Id = id;
        this.Name = name;
        this.Version = version;
        this.IsEnabled = isEnabled;
        this.ManifestEnabled = manifestEnabled;
        this.HasAssets = hasAssets;
        this.HasConfig = hasConfig;
        this.HasScripts = hasScripts;
        this.Description = description;
    }

    /// <summary>Unique mod identifier from <c>mod.json</c>.</summary>
    public string Id { get; }

    /// <summary>Display name from <c>mod.json</c>.</summary>
    public string Name { get; }

    /// <summary>Version string from <c>mod.json</c>.</summary>
    public string Version { get; }

    /// <summary>Short summary from <c>mod.json</c>, when declared.</summary>
    public string Description { get; }

    /// <summary>Whether the mod is currently enabled in UI state (saved to <c>mods.json</c> on Done).</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Whether <c>mod.json</c> declares <c>enabled: true</c> by default.</summary>
    public bool ManifestEnabled { get; }

    /// <summary>Whether this mod provides <c>assets/</c> overrides.</summary>
    public bool HasAssets { get; }

    /// <summary>Whether this mod provides <c>config/</c> patches.</summary>
    public bool HasConfig { get; }

    /// <summary>Whether this mod provides <c>scripts/</c> behavior.</summary>
    public bool HasScripts { get; }
}
