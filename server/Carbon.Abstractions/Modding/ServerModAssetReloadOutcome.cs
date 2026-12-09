// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.Abstractions.Modding;

/// <summary>
/// Outcome raised when active server mods or synced mod assets change on hot-reload (ADR-071).
/// </summary>
public sealed record ServerModAssetReloadOutcome(
    uint ManifestVersion,
    IReadOnlyList<ServerModSummary> ServerMods,
    int AssetCount);
