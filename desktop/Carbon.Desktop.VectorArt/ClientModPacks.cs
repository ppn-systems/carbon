// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.VectorArt.Compilation;

namespace Carbon.Desktop.VectorArt;

/// <summary>
/// The mod packs a client can actually start with: the files it parses at start are parsed here first, so a pack with a
/// bad one is left out instead of closing the game.
/// </summary>
public static class ClientModPacks
{
    /// <summary>Gets the asset directories of the packs under <paramref name="modsDirectory"/> that load.</summary>
    public static ModAssetRoots Discover(string? modsDirectory) => ModAssetRoots.Discover(modsDirectory, Check);

    /// <summary>Parses the localization tables and vector art of <paramref name="pack"/>.</summary>
    /// <exception cref="InvalidDataException">One of them cannot be read.</exception>
    public static void Check(ModPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        try
        {
            if (pack.LocalizationDirectory is { Length: > 0 } localization)
            {
                string[] tables = Directory.GetFiles(localization, "*.ini");
                for (int i = 0; i < tables.Length; i++)
                {
                    _ = LocaleCatalog.LoadTable(tables[i]);
                }
            }

            if (pack.ArtDirectory is { Length: > 0 } art)
            {
                VectorArtCatalogLoader.ApplyOverlayDirectory(new VectorArtLibrary(), art);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Whatever a parser throws for a bad file means the same here.
            throw new InvalidDataException($"Mod '{pack.Manifest.Id}' has an unreadable asset: {ex.Message}", ex);
        }
    }
}
