// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.Infrastructure.Config;

/// <summary>
/// Immutable server-side inventory of active community mods and their syncable <c>assets/*</c> payloads (ADR-071).
/// </summary>
internal sealed record ServerModAssetSnapshot(
    uint ManifestVersion,
    ServerModSummary[] ServerMods,
    ServerModAssetEntry[] Entries,
    FrozenDictionary<string, ServerModAssetEntry> ByPath)
{
    public static ServerModAssetSnapshot Empty { get; } = new(
        1,
        [],
        [],
        FrozenDictionary<string, ServerModAssetEntry>.Empty);
}
