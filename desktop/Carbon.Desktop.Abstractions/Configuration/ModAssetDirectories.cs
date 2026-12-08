// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Configuration.Modding;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Projects layered client resource-pack directories (<c>assets/localization</c>, <c>assets/art</c>,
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

    /// <summary>Projects client resource-pack directories from an already-discovered <paramref name="mods"/> list.</summary>
    public static ModAssetDirectories FromMods(IReadOnlyList<ModPackEntry> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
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
            ModPackEntry mod = mods[i];
            if (mod.LocalizationDirectory is { Length: > 0 } locDir)
            {
                loc.Add(locDir);
            }

            if (mod.ArtDirectory is { Length: > 0 } artDir)
            {
                art.Add(artDir);
            }

            if (mod.AudioDirectory is { Length: > 0 } audioDir)
            {
                audio.Add(audioDir);
            }

            if (mod.VfxDirectory is { Length: > 0 } vfxDir)
            {
                vfx.Add(vfxDir);
            }
        }

        return new ModAssetDirectories(mods, loc, art, audio, vfx);
    }

    /// <summary>Discovers active mods under <paramref name="modsDirectory"/> and collects existing asset overlay subdirectories.</summary>
    public static ModAssetDirectories Discover(string? modsDirectory) =>
        FromMods(ModPackDiscovery.Discover(modsDirectory));
}
