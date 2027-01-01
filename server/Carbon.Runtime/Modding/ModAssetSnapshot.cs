// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.Runtime.Modding;

/// <summary>
/// Immutable server-side inventory of active community mods and their syncable <c>assets/*</c> payloads (ADR-071).
/// </summary>
internal sealed record ModAssetSnapshot(
    uint ManifestVersion,
    ServerModSummary[] ServerMods,
    ModAssetEntry[] Entries,
    FrozenDictionary<string, ModAssetEntry> ByPath)
{
    public static ModAssetSnapshot Empty { get; } = new(
        1,
        [],
        [],
        FrozenDictionary<string, ModAssetEntry>.Empty);
}
