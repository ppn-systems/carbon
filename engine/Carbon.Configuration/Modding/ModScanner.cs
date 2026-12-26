// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;

namespace Carbon.Configuration.Modding;

/// <summary>
/// One scan of <c>mods/</c>: reads the unpacked folders and unpacks the archives, telling each fault to its caller as it
/// is met. A caller that throws there ends the scan.
/// </summary>
internal sealed class ModScanner
{
    private readonly string _modsDirectory;
    private readonly string _cacheRoot;
    private readonly Action<ModScanFault> _onFault;
    private readonly List<ModPack> _packs = [];
    private readonly HashSet<string> _seenIds = new(StringComparer.Ordinal);
    private readonly HashSet<string> _duplicates = new(StringComparer.Ordinal);

    private ModScanner(string modsDirectory, string cacheRoot, Action<ModScanFault> onFault)
    {
        _modsDirectory = modsDirectory;
        _cacheRoot = cacheRoot;
        _onFault = onFault;
    }

    /// <summary>Returns every pack of <paramref name="modsDirectory"/> that can be read and has an id of its own.</summary>
    public static List<ModPack> Scan(string modsDirectory, string? archiveCacheRoot, Action<ModScanFault> onFault)
    {
        string cacheRoot = string.IsNullOrWhiteSpace(archiveCacheRoot)
            ? Path.Combine(modsDirectory, ".cache")
            : Path.GetFullPath(archiveCacheRoot);
        ModScanner scanner = new(modsDirectory, cacheRoot, onFault);
        scanner.ReadAll();
        return scanner._packs;
    }

    private void ReadAll()
    {
        string[] folders;
        List<string> archives = [];
        try
        {
            folders = Directory.GetDirectories(_modsDirectory);
            archives.AddRange(Directory.GetFiles(_modsDirectory, "*.zip", SearchOption.TopDirectoryOnly));
            archives.AddRange(Directory.GetFiles(_modsDirectory, "*.cpack", SearchOption.TopDirectoryOnly));
        }
        catch (Exception ex) when (ModScanFault.IsBadFile(ex))
        {
            _onFault(new ModScanFault(Path.GetFileName(_modsDirectory), ModLeftOutReason.Broken, ex));
            return;
        }

        Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < folders.Length; i++)
        {
            string folder = folders[i];
            if (!Path.GetFileName(folder).StartsWith('.') && File.Exists(Path.Combine(folder, ModPackFormat.ManifestFileName)))
            {
                this.Read(folder, archivePath: null);
            }
        }

        archives.Sort(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < archives.Count; i++)
        {
            this.Read(folder: null, archives[i]);
        }

        // Neither of two packs with one id can be told to be the right one.
        _ = _packs.RemoveAll(pack => _duplicates.Contains(pack.Manifest.Id));
    }

    // The pack of a folder, or of an archive when folder is null.
    private void Read(string? folder, string? archivePath)
    {
        string name = Path.GetFileName(archivePath ?? folder!);
        ModScanFault? fault;
        try
        {
            string root = folder ?? ModArchiveExtractor.Extract(archivePath!, _cacheRoot);
            fault = File.Exists(Path.Combine(root, ModPackFormat.ManifestFileName))
                ? this.Add(root, archivePath)
                : new ModScanFault(name, ModLeftOutReason.NoManifest,
                    new InvalidDataException($"Mod archive '{name}' does not contain a root {ModPackFormat.ManifestFileName}."));
        }
        catch (Exception ex) when (ModScanFault.IsBadFile(ex))
        {
            fault = new ModScanFault(name, ModLeftOutReason.Broken, ex);
        }

        if (fault is not null)
        {
            _onFault(fault);
        }
    }

    private ModScanFault? Add(string root, string? archivePath)
    {
        string manifestPath = Path.Combine(root, ModPackFormat.ManifestFileName);
        ModManifest manifest = ModManifest.LoadFromJson(File.ReadAllText(manifestPath), manifestPath);
        if (!_seenIds.Add(manifest.Id))
        {
            _ = _duplicates.Add(manifest.Id);
            return new ModScanFault(Path.GetFileName(archivePath ?? root), ModLeftOutReason.DuplicateId,
                new InvalidDataException($"Duplicate mod id '{manifest.Id}' discovered in '{root}'."), manifest.Id);
        }

        _packs.Add(ModLayoutScanner.Scan(manifest, root, archivePath is not null, archivePath));
        return null;
    }
}
