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
        bool isArchive,
        string? archivePath,
        IReadOnlyDictionary<string, string> configFiles,
        string? artDirectory,
        string? audioDirectory,
        string? vfxDirectory,
        string? localizationDirectory,
        IReadOnlyList<string> scriptFiles,
        string? packIconPath = null)
    {
        this.Manifest = manifest;
        this.RootDirectory = rootDirectory;
        this.IsArchive = isArchive;
        this.ArchivePath = archivePath;
        this.ConfigFiles = configFiles;
        this.ArtDirectory = artDirectory;
        this.AudioDirectory = audioDirectory;
        this.VfxDirectory = vfxDirectory;
        this.LocalizationDirectory = localizationDirectory;
        this.ScriptFiles = scriptFiles;
        this.PackIconPath = packIconPath;
    }

    /// <summary>Gets the validated <c>mod.json</c> manifest.</summary>
    public ModManifest Manifest { get; }

    /// <summary>Gets the extracted/folder root directory of this mod.</summary>
    public string RootDirectory { get; }

    /// <summary>Gets whether this pack came from a <c>.zip</c> / <c>.cpack</c> archive.</summary>
    public bool IsArchive { get; }

    /// <summary>Gets the original archive file path when <see cref="IsArchive"/> is true.</summary>
    public string? ArchivePath { get; }

    /// <summary>Gets server config document paths keyed by lowercase config document name (without <c>.json</c>).</summary>
    public IReadOnlyDictionary<string, string> ConfigFiles { get; }

    /// <summary>Gets the optional <c>assets/art</c> directory path.</summary>
    public string? ArtDirectory { get; }

    /// <summary>Gets the optional <c>assets/audio</c> directory path.</summary>
    public string? AudioDirectory { get; }

    /// <summary>Gets the optional <c>assets/vfx</c> directory path.</summary>
    public string? VfxDirectory { get; }

    /// <summary>Gets the optional <c>assets/localization</c> directory path.</summary>
    public string? LocalizationDirectory { get; }

    /// <summary>Gets the sorted paths of <c>scripts/*.script.json</c> files declared by this mod.</summary>
    public IReadOnlyList<string> ScriptFiles { get; }

    /// <summary>Gets the optional <c>pack.png</c> icon file path when present in the pack root.</summary>
    public string? PackIconPath { get; }
}
