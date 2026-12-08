// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Configuration.Modding;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Projects layered client resource-pack root directories (<c>assets/localization</c>, <c>assets/art</c>,
/// <c>assets/audio</c>, <c>assets/vfx</c>) from discovered community mod packs in deterministic load order (ADR-069).
/// </summary>
public sealed class ModAssetRoots
{
    private ModAssetRoots(
        IReadOnlyList<ModPack> mods,
        IReadOnlyList<string> localization,
        IReadOnlyList<string> art,
        IReadOnlyList<string> audio,
        IReadOnlyList<string> vfx)
    {
        this.Mods = mods;
        this.Localization = localization;
        this.Art = art;
        this.Audio = audio;
        this.Vfx = vfx;
    }

    /// <summary>Gets an empty overlay set when no mods are installed.</summary>
    public static ModAssetRoots Empty { get; } = new([], [], [], [], []);

    /// <summary>Gets discovered active mod packs in load order.</summary>
    public IReadOnlyList<ModPack> Mods { get; }

    /// <summary>Gets existing <c>assets/localization</c> directories across loaded mods in load order.</summary>
    public IReadOnlyList<string> Localization { get; }

    /// <summary>Gets existing <c>assets/art</c> directories across loaded mods in load order.</summary>
    public IReadOnlyList<string> Art { get; }

    /// <summary>Gets existing <c>assets/audio</c> directories across loaded mods in load order.</summary>
    public IReadOnlyList<string> Audio { get; }

    /// <summary>Gets existing <c>assets/vfx</c> directories across loaded mods in load order.</summary>
    public IReadOnlyList<string> Vfx { get; }

    /// <summary>Projects client resource-pack directories from an already-discovered <paramref name="mods"/> list.</summary>
    public static ModAssetRoots FromMods(IReadOnlyList<ModPack> mods)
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
            ModPack mod = mods[i];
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

        return new ModAssetRoots(mods, loc, art, audio, vfx);
    }

    /// <summary>Discovers active mods under <paramref name="modsDirectory"/> and collects existing asset overlay subdirectories.</summary>
    public static ModAssetRoots Discover(string? modsDirectory) =>
        FromMods(ModDiscovery.Discover(modsDirectory));
}
