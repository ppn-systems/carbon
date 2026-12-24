// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Projects layered client resource-pack root directories (<c>assets/localization</c>, <c>assets/art</c>,
/// <c>assets/audio</c>, <c>assets/vfx</c>) across server-synced mods and local client packs in deterministic load order
/// (ADR-069, ADR-071).
/// </summary>
public sealed class ModAssetRoots
{
    private ModAssetRoots(
        IReadOnlyList<ServerModSummary> serverMods,
        IReadOnlyList<ModPack> mods,
        IReadOnlyList<string> localization,
        IReadOnlyList<string> art,
        IReadOnlyList<string> audio,
        IReadOnlyList<string> vfx)
    {
        this.ServerMods = serverMods;
        this.Mods = mods;
        this.Localization = localization;
        this.Art = art;
        this.Audio = audio;
        this.Vfx = vfx;
    }

    /// <summary>Gets an empty overlay set when no mods are installed or synced.</summary>
    public static ModAssetRoots Empty { get; } = new([], [], [], [], [], []);

    /// <summary>Gets active server mods advertised for the current session in server load order (ADR-071).</summary>
    public IReadOnlyList<ServerModSummary> ServerMods { get; }

    /// <summary>Gets discovered active local mod packs in load order.</summary>
    public IReadOnlyList<ModPack> Mods { get; }

    /// <summary>Gets effective <c>assets/localization</c> directories (server-synced, then local overrides).</summary>
    public IReadOnlyList<string> Localization { get; }

    /// <summary>Gets effective <c>assets/art</c> directories (server-synced, then local overrides).</summary>
    public IReadOnlyList<string> Art { get; }

    /// <summary>Gets effective <c>assets/audio</c> directories (server-synced, then local overrides).</summary>
    public IReadOnlyList<string> Audio { get; }

    /// <summary>Gets effective <c>assets/vfx</c> directories (server-synced, then local overrides).</summary>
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

        return new ModAssetRoots([], mods, loc, art, audio, vfx);
    }

    /// <summary>
    /// Layers server-synced mod assets underneath local client packs (<c>resources/</c> → server → local, ADR-071).
    /// </summary>
    public static ModAssetRoots Compose(SyncedServerModAssets? serverAssets, ModAssetRoots? localAssets)
    {
        SyncedServerModAssets server = serverAssets ?? SyncedServerModAssets.Empty;
        ModAssetRoots local = localAssets ?? Empty;
        if (server.ServerMods.Count == 0 && local.Mods.Count == 0 &&
            server.ArtDirectories.Count == 0 && server.AudioDirectories.Count == 0 &&
            server.VfxDirectories.Count == 0 && server.LocalizationDirectories.Count == 0)
        {
            return Empty;
        }

        return new ModAssetRoots(
            server.ServerMods,
            local.Mods,
            Combine(server.LocalizationDirectories, local.Localization),
            Combine(server.ArtDirectories, local.Art),
            Combine(server.AudioDirectories, local.Audio),
            Combine(server.VfxDirectories, local.Vfx));
    }

    /// <summary>Discovers active mods under <paramref name="modsDirectory"/> and collects existing asset overlay subdirectories.</summary>
    public static ModAssetRoots Discover(string? modsDirectory, Action<ModPack>? check = null) =>
        FromMods(ModDiscovery.DiscoverAvailable(modsDirectory, check: check));

    private static string[] Combine(IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        if (first.Count == 0 && second.Count == 0)
        {
            return [];
        }

        string[] combined = new string[first.Count + second.Count];
        for (int i = 0; i < first.Count; i++)
        {
            combined[i] = first[i];
        }

        for (int i = 0; i < second.Count; i++)
        {
            combined[first.Count + i] = second[i];
        }

        return combined;
    }
}
