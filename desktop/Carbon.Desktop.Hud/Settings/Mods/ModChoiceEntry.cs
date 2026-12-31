// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration.Modding;

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>One local pack of a <see cref="ModChoice"/>: what was found, and what the player and the rules made of it.</summary>
public sealed class ModChoiceEntry
{
    internal ModChoiceEntry(DiscoveredModEntry found)
    {
        this.Found = found;
        this.IsEnabled = found.IsEnabled;
        string version = found.Manifest.CarbonApiVersion;
        this.IsApiCompatible = string.IsNullOrWhiteSpace(version) || ModManifest.IsSupportedApiVersion(version);
    }

    /// <summary>Gets the pack as it was found.</summary>
    public DiscoveredModEntry Found { get; }

    /// <summary>Gets the pack's id.</summary>
    public string Id => this.Found.Manifest.Id;

    /// <summary>Gets whether the pack is chosen.</summary>
    public bool IsEnabled { get; internal set; }

    /// <summary>Gets whether the pack targets this build's modding API.</summary>
    public bool IsApiCompatible { get; }

    /// <summary>Gets what the pack needs that is not there: among the chosen for a chosen pack, else among all.</summary>
    public IReadOnlyList<string> MissingDependencies { get; internal set; } = [];
}
