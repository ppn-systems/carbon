// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Resolved descriptor of a discovered, validated, and dependency-sorted mod pack (ADR-069).
/// </summary>
public sealed class ModPack
{
    /// <summary>Initializes a new instance of the <see cref="ModPack"/> class.</summary>
    public ModPack(
        ModManifest manifest,
        string rootDirectory,
        string? archivePath,
        IReadOnlyDictionary<string, string> configFiles,
        ModAssetFolders assets,
        IReadOnlyList<string> scriptFiles,
        string? packIconPath = null)
    {
        this.Manifest = manifest;
        this.RootDirectory = rootDirectory;
        this.ArchivePath = archivePath;
        this.ConfigFiles = configFiles;
        this.Assets = assets;
        this.ScriptFiles = scriptFiles;
        this.PackIconPath = packIconPath;
    }

    /// <summary>Gets the validated <c>mod.json</c> manifest.</summary>
    public ModManifest Manifest { get; }

    /// <summary>Gets the extracted/folder root directory of this mod.</summary>
    public string RootDirectory { get; }

    /// <summary>Gets whether this pack came from a <c>.zip</c> / <c>.cpack</c> archive.</summary>
    public bool IsArchive => this.ArchivePath is not null;

    /// <summary>Gets the original archive file path, or <see langword="null"/> when the pack is a folder.</summary>
    public string? ArchivePath { get; }

    /// <summary>Gets server config document paths keyed by lowercase config document name (without <c>.json</c>).</summary>
    public IReadOnlyDictionary<string, string> ConfigFiles { get; }

    /// <summary>Gets the folders under <c>assets/</c> the pack brings.</summary>
    public ModAssetFolders Assets { get; }

    /// <summary>Gets the sorted paths of <c>scripts/*.script.json</c> files declared by this mod.</summary>
    public IReadOnlyList<string> ScriptFiles { get; }

    /// <summary>Gets the optional <c>pack.png</c> icon file path when present in the pack root.</summary>
    public string? PackIconPath { get; }
}
