// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Optional <c>mods/mods.json</c> disable and load-order file allowing server admins or players to toggle or
/// prioritize installed mods without deleting or editing pack manifests (ADR-069, ADR-071).
/// </summary>
public sealed class ModToggleDocument
{
    /// <summary>IDs of mods in <c>mods/</c> that should remain disabled.</summary>
    public List<string> DisabledMods { get; set; } = [];

    /// <summary>
    /// Optional explicit load-order list of mod IDs (earlier entries load first; later entries override earlier ones).
    /// Unlisted mods fall back to their manifest <c>loadOrder</c> and ID (ADR-071).
    /// </summary>
    public List<string> LoadOrder { get; set; } = [];

    /// <summary>
    /// Gets whether the pack of <paramref name="manifest"/> is on: it is not disabled, and its manifest switches it on or
    /// the load order names it, which is how whoever chose a pack has it.
    /// </summary>
    public bool IsOn(ModManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return !this.DisabledMods.Contains(manifest.Id) && (manifest.Enabled || this.LoadOrder.Contains(manifest.Id));
    }
}
