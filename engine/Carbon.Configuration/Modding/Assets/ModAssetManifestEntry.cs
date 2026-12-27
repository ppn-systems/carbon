// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Assets;

/// <summary>
/// One validated entry inside a server <c>ModAssetManifestChangedEvent</c> (ADR-071).
/// </summary>
public readonly record struct ModAssetManifestEntry(string Path, ulong ContentHash, int ByteLength);
