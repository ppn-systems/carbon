// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Modding;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Resolves layered client resource-pack directories (<c>assets/localization</c>, <c>assets/art</c>,
/// <c>assets/audio</c>, <c>assets/vfx</c>) from discovered community mod packs in deterministic load order (ADR-069).
/// </summary>
public sealed class ModAssetDirectories
{
    private ModAssetDirectories(
        IReadOnlyList<ModPackEntry> mods,
        IReadOnlyList<string> localizationDirectories,
        IReadOnlyList<string> artDirectories,
        IReadOnlyList<string> audioDirectories,
        IReadOnlyList<string> vfxDirectories)
    {
        this.Mods = mods;
        this.LocalizationDirectories = localizationDirectories;
        this.ArtDirectories = artDirectories;
        this.AudioDirectories = audioDirectories;
        this.VfxDirectories = vfxDirectories;
    }

    /// <summary>Gets an empty overlay set when no mods are installed.</summary>
    public static ModAssetDirectories Empty { get; } = new([], [], [], [], []);

    /// <summary>Gets discovered active mod packs in load order.</summary>
    public IReadOnlyList<ModPackEntry> Mods { get; }

    /// <summary>Gets existing <c>assets/localization</c> directories across loaded mods in load order.</summary>
    public IReadOnlyList<string> LocalizationDirectories { get; }

    /// <summary>Gets existing <c>assets/art</c> directories across loaded mods in load order.</summary>
    public IReadOnlyList<string> ArtDirectories { get; }

    /// <summary>Gets existing <c>assets/audio</c> directories across loaded mods in load order.</summary>
    public IReadOnlyList<string> AudioDirectories { get; }

    /// <summary>Gets existing <c>assets/vfx</c> directories across loaded mods in load order.</summary>
    public IReadOnlyList<string> VfxDirectories { get; }

    /// <summary>Discovers active mods under <paramref name="modsDirectory"/> and collects existing asset overlay subdirectories.</summary>
    public static ModAssetDirectories Discover(string? modsDirectory)
    {
        IReadOnlyList<ModPackEntry> mods = ModPackDiscovery.Discover(modsDirectory);
        if (mods.Count == 0)
        {
            return Empty;
        }

        List<string> loc = [];
        List<string> art = [];
        List<string> audio = [];
        List<string> vfx = [];

        for (int i = 0; i < mods.Count; i++)
        {
            string assetsDir = Path.Combine(mods[i].RootDirectory, "assets");
            if (!Directory.Exists(assetsDir))
            {
                continue;
            }

            AddIfExists(Path.Combine(assetsDir, "localization"), loc);
            AddIfExists(Path.Combine(assetsDir, "art"), art);
            AddIfExists(Path.Combine(assetsDir, "audio"), audio);
            AddIfExists(Path.Combine(assetsDir, "vfx"), vfx);
        }

        return new ModAssetDirectories(mods, loc, art, audio, vfx);
    }

    private static void AddIfExists(string path, List<string> target)
    {
        if (Directory.Exists(path))
        {
            target.Add(path);
        }
    }
}
