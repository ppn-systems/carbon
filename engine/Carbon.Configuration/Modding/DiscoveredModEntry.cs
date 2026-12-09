// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>
/// Summary of a discovered local community mod pack including its enabled status and declared tier contents,
/// used by client mod-management UIs (ADR-071).
/// </summary>
public sealed record DiscoveredModEntry(
    ModManifest Manifest,
    bool IsEnabled,
    bool HasConfig,
    bool HasAssets,
    bool HasScripts,
    bool IsArchive,
    string RootDirectory,
    string? PackIconPath = null);
