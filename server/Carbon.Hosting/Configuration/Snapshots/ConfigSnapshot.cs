// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding;

using Carbon.Hosting.Modding;

namespace Carbon.Hosting.Configuration.Snapshots;
/// <summary>
/// Immutable compiled config snapshot combining canonicalized documents, manifest metadata, active mod packs,
/// and synced mod assets (ADR-014, ADR-069, ADR-071).
/// </summary>
internal sealed record ConfigSnapshot(
    ConfigManifestEntry[] Entries,
    ConfigCatalog Catalog,
    IReadOnlyList<ModPack> Mods,
    ModAssetSnapshot Assets,
    bool ModsChangedSincePrevious = false,
    bool AssetsChangedSincePrevious = false)
{
    /// <summary>Gets the mod overlays left out of the documents, as <c>mod/config/file.json</c>.</summary>
    public IReadOnlyList<string> IgnoredOverlays { get; init; } = [];
}
