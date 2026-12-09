// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration.Modding;

namespace Carbon.ModTool;

/// <summary>
/// Validation summary produced by <see cref="ModPackValidator"/> for a mod folder or <c>.zip</c>/<c>.cpack</c>
/// archive.
/// </summary>
public sealed class ModValidationReport
{
    internal ModValidationReport(
        IReadOnlyList<string> errors,
        IReadOnlyList<string> warnings,
        int fileCount,
        long totalBytes,
        ModManifest? manifest)
    {
        this.Errors = errors;
        this.Warnings = warnings;
        this.FileCount = fileCount;
        this.TotalBytes = totalBytes;
        this.Manifest = manifest;
    }

    /// <summary>Gets blocking validation errors (empty when valid).</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Gets non-fatal compatibility or packaging advisories.</summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>Gets total regular files discovered inside the pack.</summary>
    public int FileCount { get; }

    /// <summary>Gets total uncompressed payload bytes across all files in the pack.</summary>
    public long TotalBytes { get; }

    /// <summary>Gets the parsed <c>mod.json</c> manifest when readable.</summary>
    public ModManifest? Manifest { get; }

    /// <summary>Gets whether the mod pack passed validation with zero errors.</summary>
    public bool IsValid => this.Errors.Count == 0;
}
