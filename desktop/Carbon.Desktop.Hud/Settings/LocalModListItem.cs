// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// One local community mod/resource-pack entry presented in <see cref="SettingsModsPage"/> (ADR-071).
/// </summary>
public sealed class LocalModListItem
{
    /// <summary>Initializes a new instance of the <see cref="LocalModListItem"/> class.</summary>
    public LocalModListItem(
        string id,
        string name,
        string version,
        bool isEnabled,
        bool manifestEnabled,
        bool hasAssets,
        bool hasConfig,
        bool hasScripts)
    {
        this.Id = id;
        this.Name = name;
        this.Version = version;
        this.IsEnabled = isEnabled;
        this.ManifestEnabled = manifestEnabled;
        this.HasAssets = hasAssets;
        this.HasConfig = hasConfig;
        this.HasScripts = hasScripts;
    }

    /// <summary>Unique mod identifier.</summary>
    public string Id { get; }

    /// <summary>Human-readable mod display name.</summary>
    public string Name { get; }

    /// <summary>Mod semantic version string.</summary>
    public string Version { get; }

    /// <summary>Whether the pack is currently active in local user configuration.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Whether the underlying <c>mod.json</c> sets <c>enabled = true</c>.</summary>
    public bool ManifestEnabled { get; }

    /// <summary>Whether the mod contains client <c>assets/*</c> overlays.</summary>
    public bool HasAssets { get; }

    /// <summary>Whether the mod contains server <c>config/*.json</c> overlays.</summary>
    public bool HasConfig { get; }

    /// <summary>Whether the mod contains server <c>scripts/*.script.json</c> rules.</summary>
    public bool HasScripts { get; }
}
