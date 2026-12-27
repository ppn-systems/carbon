// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json.Nodes;

namespace Carbon.ArtStudio.Catalog;

/// <summary>Classifies any <c>.cvg.json</c> file into its <see cref="ArtCategory"/> from structure and path cues.</summary>
internal static class AssetClassifier
{
    public static bool IsFrontCompanion(string filePath) =>
        Path.GetFileName(filePath).EndsWith("_front.cvg.json", StringComparison.OrdinalIgnoreCase);

    public static bool IsCatalogFile(string filePath) =>
        string.Equals(Path.GetFileName(filePath), "catalog.cvg.json", StringComparison.OrdinalIgnoreCase);

    public static ArtCategory Classify(string filePath, JsonObject root)
    {
        string normalizedPath = filePath.Replace('\\', '/');
        if (root["propType"] is not null || root["groundShapes"] is not null ||
            root["canopyShapes"] is not null || root["canopyVariants"] is not null)
        {
            return ArtCategory.Prop;
        }

        if (root["structureType"] is not null || root["openShapes"] is not null || root["footprintWidth"] is not null ||
            root["northShapes"] is not null || root["size"] is not null)
        {
            return ArtCategory.Structure;
        }

        if (root["biomeId"] is not null || root["groundColor"] is not null)
        {
            return ArtCategory.Biome;
        }

        if (root["bonePivots"] is not null || root["animations"] is not null)
        {
            return ClassifyRig(normalizedPath, root);
        }

        string? categoryLabel = root["categoryLabel"]?.GetValue<string>();
        string fileName = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(filePath));
        if (string.Equals(categoryLabel, "Camp", StringComparison.OrdinalIgnoreCase) ||
            normalizedPath.Contains("/camp/", StringComparison.OrdinalIgnoreCase) ||
            fileName.EndsWith("_camp", StringComparison.OrdinalIgnoreCase))
        {
            return ArtCategory.CampAsset;
        }

        if (normalizedPath.Contains("/ui/", StringComparison.OrdinalIgnoreCase) ||
            fileName.StartsWith("status_", StringComparison.OrdinalIgnoreCase) ||
            fileName.StartsWith("minimap_", StringComparison.OrdinalIgnoreCase))
        {
            return ArtCategory.UiIcon;
        }

        if (root["armorVisual"] is not null || root["armorStyle"] is not null || root["armorPrimaryColor"] is not null)
        {
            return ArtCategory.Armor;
        }

        if (root["heldVisible"] is JsonValue held && held.TryGetValue(out bool isHeld) && isHeld)
        {
            return ArtCategory.WeaponOrTool;
        }

        if (root["heldRest"] is not null)
        {
            return ArtCategory.WeaponOrTool;
        }

        return ArtCategory.ConsumableOrMaterial;
    }

    private static ArtCategory ClassifyRig(string normalizedPath, JsonObject root)
    {
        string parentDir = Path.GetDirectoryName(normalizedPath) ?? string.Empty;
        string stem = Path.GetFileName(normalizedPath);
        if (stem.EndsWith(".cvg.json", StringComparison.OrdinalIgnoreCase))
        {
            stem = stem[..^".cvg.json".Length];
        }

        string frontCandidate = Path.Combine(parentDir, stem + "_front.cvg.json");
        bool hasFront = File.Exists(frontCandidate);
        if (normalizedPath.Contains("/boats/", StringComparison.OrdinalIgnoreCase) ||
            (hasFront && (stem.Contains("boat", StringComparison.OrdinalIgnoreCase) || stem.Contains("ship", StringComparison.OrdinalIgnoreCase))))
        {
            return ArtCategory.Boat;
        }

        if (normalizedPath.Contains("/mounts/", StringComparison.OrdinalIgnoreCase) || hasFront)
        {
            return ArtCategory.Mount;
        }

        if (root["supportsModularHuman"] is JsonValue mod && mod.TryGetValue(out bool isModular) && isModular)
        {
            return ArtCategory.Character;
        }

        if (root["look"] is not null || normalizedPath.Contains("/npcs/", StringComparison.OrdinalIgnoreCase))
        {
            return ArtCategory.Npc;
        }

        return ArtCategory.Monster;
    }
}
