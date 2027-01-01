// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration;

namespace Carbon.App.VectorArt;

/// <summary>
/// Locates and validates external declarative vector blueprints under <c>resources/art/</c> without needing OpenGL.
/// </summary>
public static class VectorArtValidator
{
    /// <summary>Searches application output and repository ancestors for <c>resources/art/catalog.cvg.json</c>.</summary>
    public static string? TryFindArtRootDirectory(string? hintDirectory = null) =>
        TryFindArtRootDirectory(ResourcePathLocator.Machine(), hintDirectory);

    /// <summary>Takes <paramref name="hintDirectory"/> when it holds the catalog, else searches <paramref name="resources"/>.</summary>
    public static string? TryFindArtRootDirectory(ResourceRoots resources, string? hintDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (!string.IsNullOrWhiteSpace(hintDirectory) && File.Exists(Path.Combine(hintDirectory, "catalog.cvg.json")))
        {
            return Path.GetFullPath(hintDirectory);
        }

        return resources.TryFindDirectory("catalog.cvg.json", "art");
    }

    /// <summary>Loads, compiles, and verifies all <c>.cvg.json</c> assets in <paramref name="artRoot"/>.</summary>
    internal static VectorArtValidationSummary ValidateDirectory(string artRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(artRoot);

        VectorArtLibrary lib = VectorArtLibrary.LoadFromDirectory(artRoot);
        int rasterCount = Directory.GetFiles(artRoot, "*.png", SearchOption.AllDirectories).Length +
            Directory.GetFiles(artRoot, "*.jpg", SearchOption.AllDirectories).Length;

        return new VectorArtValidationSummary(
            lib.CharacterCount,
            lib.MonsterCount,
            lib.NpcCount,
            lib.ItemCount,
            lib.PropCount,
            lib.BiomeCount,
            lib.StructureCount,
            lib.RideCount,
            rasterCount);
    }
}
