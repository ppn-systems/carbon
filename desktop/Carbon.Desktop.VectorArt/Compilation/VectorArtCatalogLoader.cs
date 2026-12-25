// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Biomes;
using Carbon.Desktop.VectorArt.Dtos.Catalogs;

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>
/// Loads and compiles base and community-mod <c>catalog.cvg.json</c>, <c>mounts/catalog.cvg.json</c> and
/// <c>boats/catalog.cvg.json</c> manifests into a
/// <see cref="VectorArtLibrary"/> through one unified compilation pipeline (ADR-069).
/// </summary>
internal static class VectorArtCatalogLoader
{
    private const string CatalogFileName = "catalog.cvg.json";
    private const string MountFolder = "mounts";
    private const string BoatFolder = "boats";

    public static VectorArtLibrary LoadFromDirectory(string artRoot, IReadOnlyList<string>? overlayDirectories)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(artRoot);

        string catalogPath = Path.Combine(artRoot, CatalogFileName);
        if (!File.Exists(catalogPath))
        {
            throw new FileNotFoundException($"Vector catalog not found: {catalogPath}", catalogPath);
        }

        CvgCatalogDto catalog = JsonSerializer.Deserialize(
            File.ReadAllText(catalogPath),
            CvgJsonContext.Default.CvgCatalogDto)
            ?? throw new InvalidDataException("catalog.cvg.json deserialized to null.");

        VectorArtLibrary lib = new();
        ApplyCatalog(lib, artRoot, catalog);
        ApplyRideCatalogs(lib, artRoot);

        if (overlayDirectories is not null)
        {
            for (int i = 0; i < overlayDirectories.Count; i++)
            {
                ApplyOverlayDirectory(lib, overlayDirectories[i]);
            }
        }

        return lib;
    }

    public static void ApplyOverlayDirectory(VectorArtLibrary target, string artDirectory)
    {
        if (string.IsNullOrWhiteSpace(artDirectory))
        {
            return;
        }

        string catalogPath = Path.Combine(artDirectory, CatalogFileName);
        if (File.Exists(catalogPath))
        {
            CvgCatalogDto? catalog = JsonSerializer.Deserialize(
                File.ReadAllText(catalogPath),
                CvgJsonContext.Default.CvgCatalogDto);
            if (catalog is not null)
            {
                ApplyCatalog(target, artDirectory, catalog);
            }
        }

        // A mod may bring mounts or boats alone, without a main catalogue.
        ApplyRideCatalogs(target, artDirectory);
    }

    private static void ApplyRideCatalogs(VectorArtLibrary target, string artDirectory)
    {
        List<CvgRideEntryDto> mounts = ReadRides(artDirectory, MountFolder)?.Mounts ?? [];
        for (int i = 0; i < mounts.Count; i++)
        {
            target.SetRideArt(RideArtCompiler.CompileMount(artDirectory, mounts[i]));
        }

        List<CvgRideEntryDto> boats = ReadRides(artDirectory, BoatFolder)?.Boats ?? [];
        for (int i = 0; i < boats.Count; i++)
        {
            target.SetRideArt(RideArtCompiler.CompileBoat(artDirectory, boats[i]));
        }
    }

    private static CvgRideCatalogDto? ReadRides(string artDirectory, string folder)
    {
        string catalogPath = Path.Combine(artDirectory, folder, CatalogFileName);
        return File.Exists(catalogPath)
            ? JsonSerializer.Deserialize(File.ReadAllText(catalogPath), CvgJsonContext.Default.CvgRideCatalogDto)
            : null;
    }

    private static void ApplyCatalog(VectorArtLibrary target, string artDirectory, CvgCatalogDto catalog)
    {
        Dictionary<string, CompiledVectorRig> compiledCache = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < catalog.Characters.Count; i++)
        {
            CvgCharacterCatalogDto entry = catalog.Characters[i];
            string fullPath = Path.GetFullPath(Path.Combine(artDirectory, entry.File));
            if (!compiledCache.TryGetValue(fullPath, out CompiledVectorRig? compiled))
            {
                compiled = CvgBlueprintCompiler.CompileRig(fullPath, entry.Title, 1, entry.AccentColor);
                compiledCache[fullPath] = compiled;
            }

            target.SetCharacterRig(entry.File, compiled);
        }

        for (int i = 0; i < catalog.Monsters.Count; i++)
        {
            CvgArchetypeCatalogDto entry = catalog.Monsters[i];
            CompiledVectorRig compiled = CvgBlueprintCompiler.CompileRig(
                Path.Combine(artDirectory, entry.File),
                entry.Title,
                entry.Level,
                entry.AccentColor,
                entry.Elite);
            if (compiled.Arrival is null)
            {
                throw new InvalidDataException(
                    $"Monster rig '{entry.File}' names no arrival (rise, leap, gather or burn) in {Path.Combine(artDirectory, entry.File)}");
            }

            target.SetMonsterRig(entry.ArchetypeId, compiled);
        }

        for (int i = 0; i < catalog.Npcs.Count; i++)
        {
            CvgArchetypeCatalogDto entry = catalog.Npcs[i];
            CompiledVectorRig compiled = CvgBlueprintCompiler.CompileRig(
                Path.Combine(artDirectory, entry.File),
                entry.Title,
                1,
                entry.AccentColor);
            target.SetNpcRig(entry.ArchetypeId, compiled);
        }

        for (int i = 0; i < catalog.Items.Count; i++)
        {
            CvgItemCatalogDto entry = catalog.Items[i];
            CompiledItemVectorArt compiled = CvgBlueprintCompiler.CompileItem(Path.Combine(artDirectory, entry.File));
            target.SetItemArt(entry.ItemId, compiled);
        }

        for (int i = 0; i < catalog.UiIcons.Count; i++)
        {
            CvgUiIconCatalogDto entry = catalog.UiIcons[i];
            target.SetUiIcon(entry.Id, CvgBlueprintCompiler.CompileItem(Path.Combine(artDirectory, entry.File)));
        }

        if (catalog.TreeSapling is { File.Length: > 0 } sapling)
        {
            target.SetTreeSapling(CvgBlueprintCompiler.CompileProp(Path.Combine(artDirectory, sapling.File)));
        }

        for (int i = 0; i < catalog.Props.Count; i++)
        {
            CvgPropCatalogDto entry = catalog.Props[i];
            target.SetPropArt(entry.PropType, CvgBlueprintCompiler.CompileProp(Path.Combine(artDirectory, entry.File)));
        }

        for (int i = 0; i < catalog.Biomes.Count; i++)
        {
            CvgBiomeCatalogDto entry = catalog.Biomes[i];
            target.SetBiomeArt(entry.BiomeId, CvgBlueprintCompiler.CompileBiome(Path.Combine(artDirectory, entry.File)));
        }

        for (int i = 0; i < catalog.Structures.Count; i++)
        {
            CvgStructureCatalogDto entry = catalog.Structures[i];
            target.SetStructureArt(entry.StructureType, CvgBlueprintCompiler.CompileStructure(Path.Combine(artDirectory, entry.File)));
        }
    }
}
