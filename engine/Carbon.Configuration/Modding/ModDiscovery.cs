// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace Carbon.Configuration.Modding;

/// <summary>
/// The community mod packs of <c>mods/</c> as a server, a client and the Settings list take them (ADR-069, ADR-071).
/// </summary>
public static class ModDiscovery
{
    /// <summary>
    /// Returns the packs that are on in <paramref name="modsDirectory"/>, in load order by dependencies, <c>mods.json</c> and
    /// <see cref="ModManifest.LoadOrder"/>; none if it does not exist. The first fault is thrown: this is how a server takes
    /// its mods.
    /// </summary>
    public static IReadOnlyList<ModPack> Discover(string? modsDirectory, string? archiveCacheRoot = null)
    {
        if (string.IsNullOrWhiteSpace(modsDirectory) || !Directory.Exists(modsDirectory))
        {
            return [];
        }

        string fullModsDir = Path.GetFullPath(modsDirectory);
        ModSelection selection = ModSelection.Read(fullModsDir, Refuse);
        (List<ModPack> on, _) = selection.Part(ModScanner.Scan(fullModsDir, archiveCacheRoot, Refuse));
        return ModDependencySorter.Sort(CollectionsMarshal.AsSpan(on), selection.Priorities);
    }

    /// <summary>
    /// <see cref="Discover"/> for a client, which has to start whatever is in <c>mods/</c>: a pack that cannot be used
    /// is left out with the packs that need it, and named in <paramref name="leftOut"/>. <paramref name="check"/> throws
    /// <see cref="InvalidDataException"/> for a pack whose contents the client cannot read. A server uses
    /// <see cref="Discover"/>, which refuses instead.
    /// </summary>
    public static IReadOnlyList<ModPack> DiscoverAvailable(
        string? modsDirectory,
        ICollection<ModLeftOut>? leftOut = null,
        string? archiveCacheRoot = null,
        Action<ModPack>? check = null) =>
        Available(modsDirectory, archiveCacheRoot, leftOut ?? [], check).Loadable;

    /// <summary>
    /// Scans <paramref name="modsDirectory"/> and returns every valid mod pack (enabled packs first in effective
    /// load order, followed by disabled packs) for Settings UI presentation (ADR-071).
    /// </summary>
    public static DiscoveredModEntry[] DiscoverAll(
        string? modsDirectory,
        string? archiveCacheRoot = null,
        ICollection<ModLeftOut>? leftOut = null,
        Action<ModPack>? check = null)
    {
        (ModSelection? selection, List<ModPack> on, List<ModPack> off, ModPack[] loadable) =
            Available(modsDirectory, archiveCacheRoot, leftOut ?? [], check);
        if (selection is null)
        {
            return [];
        }

        // The Settings list still shows every enabled pack, not only those that load, so the player can act on it.
        ModPack[] listed = loadable;
        if (loadable.Length != on.Count)
        {
            selection.Sort(on);
            listed = [.. on];
        }

        selection.Sort(off);
        List<DiscoveredModEntry> entries = new(listed.Length + off.Count);
        for (int i = 0; i < listed.Length; i++)
        {
            entries.Add(ToEntry(listed[i], isEnabled: true));
        }

        for (int i = 0; i < off.Count; i++)
        {
            entries.Add(ToEntry(off[i], isEnabled: false));
        }

        return [.. entries];
    }

    private static (ModSelection? Selection, List<ModPack> On, List<ModPack> Off, ModPack[] Loadable) Available(
        string? modsDirectory,
        string? archiveCacheRoot,
        ICollection<ModLeftOut> leftOut,
        Action<ModPack>? check)
    {
        if (string.IsNullOrWhiteSpace(modsDirectory) || !Directory.Exists(modsDirectory))
        {
            return (null, [], [], []);
        }

        void Note(ModScanFault fault) => leftOut.Add(new ModLeftOut(fault.Place, fault.Reason, fault.Detail));

        string fullModsDir = Path.GetFullPath(modsDirectory);
        ModSelection selection = ModSelection.Read(fullModsDir, Note);
        (List<ModPack> on, List<ModPack> off) = selection.Part(ModScanner.Scan(fullModsDir, archiveCacheRoot, Note));
        ModPack[] loadable = ModDependencySorter.Sort(CollectionsMarshal.AsSpan(ModLoadSet.Of(on, check, leftOut)), selection.Priorities);
        return (selection, on, off, loadable);
    }

    // A server refuses at the first fault, with what was thrown there.
    private static void Refuse(ModScanFault fault) => ExceptionDispatchInfo.Throw(fault.Cause);

    private static DiscoveredModEntry ToEntry(ModPack pack, bool isEnabled)
    {
        bool hasAssets = pack.ArtDirectory is not null
            || pack.AudioDirectory is not null
            || pack.VfxDirectory is not null
            || pack.LocalizationDirectory is not null;
        return new DiscoveredModEntry(
            pack.Manifest,
            isEnabled,
            pack.ConfigFiles.Count > 0,
            hasAssets,
            pack.ScriptFiles.Count > 0,
            pack.IsArchive,
            pack.RootDirectory,
            pack.PackIconPath);
    }
}
