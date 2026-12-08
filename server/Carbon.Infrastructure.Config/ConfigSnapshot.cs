// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding;

namespace Carbon.Infrastructure.Config;

/// <summary>
/// Immutable compiled config snapshot combining canonicalized documents, manifest metadata, and active mod packs
/// (ADR-014, ADR-069).
/// </summary>
internal sealed record ConfigSnapshot(
    ConfigManifestEntry[] Entries,
    ConfigCatalog Catalog,
    IReadOnlyList<ModPackEntry> Mods,
    bool ModsChangedSincePrevious = false);
