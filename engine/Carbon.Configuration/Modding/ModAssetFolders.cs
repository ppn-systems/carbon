// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;

namespace Carbon.Configuration.Modding;

/// <summary>The folders under <c>assets/</c> a mod pack brings, each <see langword="null"/> when it has none.</summary>
/// <param name="Art">The <c>assets/art</c> directory path.</param>
/// <param name="Audio">The <c>assets/audio</c> directory path.</param>
/// <param name="Vfx">The <c>assets/vfx</c> directory path.</param>
/// <param name="Localization">The <c>assets/localization</c> directory path.</param>
public readonly record struct ModAssetFolders(string? Art, string? Audio, string? Vfx, string? Localization)
{
    /// <summary>Gets whether the pack brings any of them.</summary>
    public bool Any => this.Art is not null || this.Audio is not null || this.Vfx is not null || this.Localization is not null;

    /// <summary>Finds the folders there are in the pack at <paramref name="rootDirectory"/>.</summary>
    public static ModAssetFolders Under(string rootDirectory) => new(
        Existing(rootDirectory, "art"),
        Existing(rootDirectory, "audio"),
        Existing(rootDirectory, "vfx"),
        Existing(rootDirectory, "localization"));

    private static string? Existing(string rootDirectory, string name)
    {
        string path = Path.Combine(rootDirectory, "assets", name);
        return Directory.Exists(path) ? path : null;
    }
}
