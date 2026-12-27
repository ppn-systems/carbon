// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Assets;

/// <summary>
/// Summary metadata for an active server community mod advertised in <c>ModAssetManifestChangedEvent</c> (ADR-071).
/// </summary>
public sealed record ServerModSummary(string Id, string Name, string Version);
