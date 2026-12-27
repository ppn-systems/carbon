// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Biomes;

namespace Carbon.ArtStudio.Catalog;

/// <summary>
/// Stages any candidate <c>.cvg.json</c> into a temporary ADR-069 overlay directory and compiles it through Carbon's
/// real <see cref="VectorArtLibrary.LoadFromDirectory"/> pipeline.
/// </summary>
internal static class OverlayWorkspace
{
    private const ushort SyntheticEntityId = 59000;
    private const uint SyntheticItemId = 59000U;
    private const byte SyntheticWorldId = 250;

    public static CompiledTarget Compile(string artRoot, string filePath)
    {
        string fullPath = Path.GetFullPath(filePath);
        string text = File.ReadAllText(fullPath);
        JsonObject root = JsonNode.Parse(text)?.AsObject()
            ?? throw new InvalidDataException($"Expected JSON object in '{fullPath}'.");

        ArtCategory category = AssetClassifier.Classify(fullPath, root);
        string id = root["id"]?.GetValue<string>()
            ?? Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(fullPath));
        string displayName = root["displayName"]?.GetValue<string>()
            ?? root["title"]?.GetValue<string>()
            ?? id;

        string overlayDir = Path.Combine(Path.GetTempPath(), $"carbon-art-studio-{Guid.NewGuid():N}");
        string silhouetteDir = Path.Combine(Path.GetTempPath(), $"carbon-art-studio-sil-{Guid.NewGuid():N}");
        try
        {
            StageOverlay(overlayDir, artRoot, fullPath, root, category, id, displayName, silhouette: false);
            StageOverlay(silhouetteDir, artRoot, fullPath, root, category, id, displayName, silhouette: true);

            VectorArtLibrary library = VectorArtLibrary.LoadFromDirectory(artRoot, [overlayDir]);
            VectorArtLibrary silhouetteLibrary = VectorArtLibrary.LoadFromDirectory(artRoot, [silhouetteDir]);

            return ExtractTarget(fullPath, id, displayName, category, root, library, silhouetteLibrary);
        }
        finally
        {
            DeleteDirectoryQuietly(overlayDir);
            DeleteDirectoryQuietly(silhouetteDir);
        }
    }

    private static CompiledTarget ExtractTarget(
        string sourcePath,
        string id,
        string displayName,
        ArtCategory category,
        JsonObject root,
        VectorArtLibrary library,
        VectorArtLibrary silhouetteLibrary)
    {
        CompiledItemVectorArt? item = null;
        CompiledVectorRig? rig = null;
        CompiledRideArt? ride = null;
        CompiledPropArt? prop = null;
        CompiledStructureArt? structure = null;
        CompiledBiomeArt? biome = null;

        switch (category)
        {
            case ArtCategory.WeaponOrTool:
            case ArtCategory.Armor:
            case ArtCategory.ConsumableOrMaterial:
                _ = library.TryGetItem(SyntheticItemId, out item);
                break;

            case ArtCategory.UiIcon:
            case ArtCategory.CampAsset:
                _ = library.TryGetUiIcon(id, out item);
                break;

            case ArtCategory.Monster:
                _ = library.TryGetMonster(SyntheticEntityId, out rig);
                break;

            case ArtCategory.Npc:
                _ = library.TryGetNpc(SyntheticEntityId, out rig);
                break;

            case ArtCategory.Character:
                _ = library.TryGetCharacterRig($"characters/{id}.cvg.json", out rig);
                break;

            case ArtCategory.Mount:
            case ArtCategory.Boat:
                _ = library.TryGetRide(SyntheticItemId, out ride);
                break;

            case ArtCategory.Prop:
                _ = library.TryGetProp(SyntheticWorldId, out prop);
                break;

            case ArtCategory.Structure:
                _ = library.TryGetStructure(SyntheticWorldId, out structure);
                break;

            case ArtCategory.Biome:
                _ = library.TryGetBiome(SyntheticWorldId, out biome);
                break;

            default:
                break;
        }

        return new CompiledTarget(sourcePath, id, displayName, category, root, library, silhouetteLibrary, item, rig, ride, prop, structure, biome);
    }

    private static void StageOverlay(
        string overlayDir,
        string artRoot,
        string sourcePath,
        JsonObject sourceRoot,
        ArtCategory category,
        string id,
        string displayName,
        bool silhouette)
    {
        _ = Directory.CreateDirectory(overlayDir);

        JsonObject staged = JsonNode.Parse(sourceRoot.ToJsonString())!.AsObject();
        PatchIds(staged, category);
        if (silhouette)
        {
            PaintSilhouette(staged);
        }

        if (category is ArtCategory.Mount or ArtCategory.Boat)
        {
            StageRideOverlay(overlayDir, artRoot, sourcePath, staged, category, id, displayName, silhouette);
            return;
        }

        string folder = FolderFor(category);
        string assetDir = Path.Combine(overlayDir, folder);
        _ = Directory.CreateDirectory(assetDir);
        CopyAnimationsFromIfNeeded(artRoot, folder, sourcePath, staged, assetDir);
        string relativeFile = $"{folder}/{id}.cvg.json";
        File.WriteAllText(Path.Combine(overlayDir, relativeFile), staged.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

        JsonObject catalog = BuildCatalogFor(category, id, displayName, relativeFile, sourceRoot);
        File.WriteAllText(Path.Combine(overlayDir, "catalog.cvg.json"), catalog.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void StageRideOverlay(
        string overlayDir,
        string artRoot,
        string sourcePath,
        JsonObject behindJson,
        ArtCategory category,
        string id,
        string displayName,
        bool silhouette)
    {
        bool isBoat = category == ArtCategory.Boat;
        string folder = isBoat ? "boats" : "mounts";
        string dir = Path.Combine(overlayDir, folder);
        _ = Directory.CreateDirectory(dir);
        CopyAnimationsFromIfNeeded(artRoot, folder, sourcePath, behindJson, dir);

        string behindRel = $"{folder}/{id}.cvg.json";
        File.WriteAllText(Path.Combine(overlayDir, behindRel), behindJson.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

        string frontSource = sourcePath[..^".cvg.json".Length] + "_front.cvg.json";
        string frontRel = $"{folder}/{id}_front.cvg.json";
        JsonObject frontJson;
        if (File.Exists(frontSource))
        {
            frontJson = JsonNode.Parse(File.ReadAllText(frontSource))!.AsObject();
        }
        else
        {
            frontJson = new JsonObject
            {
                ["schemaVersion"] = 1,
                ["id"] = id + "_front",
                ["designHeight"] = behindJson["designHeight"]?.DeepClone() ?? 60.0,
                ["worldHeight"] = behindJson["worldHeight"]?.DeepClone() ?? 48.0,
                ["headTopOffset"] = behindJson["headTopOffset"]?.DeepClone() ?? 34.0,
                ["bonePivots"] = behindJson["bonePivots"]?.DeepClone() ?? new JsonObject(),
                ["shapes"] = new JsonArray(),
                ["animations"] = new JsonObject(),
            };
        }

        if (silhouette)
        {
            PaintSilhouette(frontJson);
        }

        File.WriteAllText(Path.Combine(overlayDir, frontRel), frontJson.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

        JsonObject? sidecar = null;
        string sidecarPath = sourcePath[..^".cvg.json".Length] + ".ride.json";
        if (File.Exists(sidecarPath))
        {
            sidecar = JsonNode.Parse(File.ReadAllText(sidecarPath))?.AsObject();
        }

        JsonObject entry = new()
        {
            ["itemId"] = SyntheticItemId,
            ["id"] = id,
            ["title"] = displayName,
            ["accentColor"] = behindJson["accentColor"]?.DeepClone() ?? "#D97706",
            ["file"] = behindRel,
            ["frontFile"] = frontRel,
            ["seat"] = sidecar?["seat"]?.DeepClone() ?? DefaultSeat(isBoat),
            ["drive"] = sidecar?["drive"]?.DeepClone() ?? (isBoat ? "sail" : "gallop"),
            ["shadowRadius"] = sidecar?["shadowRadius"]?.DeepClone() ?? (isBoat ? 15.0 : 12.0),
        };
        if (isBoat)
        {
            entry["length"] = sidecar?["length"]?.DeepClone() ?? 64.0;
            entry["beam"] = sidecar?["beam"]?.DeepClone() ?? 30.0;
        }

        JsonObject rideCatalog = new()
        {
            ["schemaVersion"] = 1,
            [folder] = new JsonArray(entry),
        };
        File.WriteAllText(Path.Combine(dir, "catalog.cvg.json"), rideCatalog.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private static JsonObject DefaultSeat(bool isBoat)
    {
        if (isBoat)
        {
            return new JsonObject
            {
                ["side"] = new JsonObject { ["x"] = -6.0, ["y"] = -4.0 },
                ["south"] = new JsonObject { ["x"] = 0.0, ["y"] = -9.0 },
                ["north"] = new JsonObject { ["x"] = 0.0, ["y"] = 2.0 },
            };
        }

        return new JsonObject
        {
            ["side"] = new JsonObject { ["x"] = -1.0, ["y"] = -20.5 },
            ["south"] = new JsonObject { ["x"] = 0.0, ["y"] = -21.0 },
            ["north"] = new JsonObject { ["x"] = 0.0, ["y"] = -21.0 },
        };
    }

    private static void PatchIds(JsonObject staged, ArtCategory category)
    {
        switch (category)
        {
            case ArtCategory.WeaponOrTool:
            case ArtCategory.Armor:
            case ArtCategory.ConsumableOrMaterial:
                staged["itemId"] = SyntheticItemId;
                break;

            case ArtCategory.Prop:
                staged["propType"] = SyntheticWorldId;
                break;

            case ArtCategory.Structure:
                staged["structureType"] = SyntheticWorldId;
                break;

            case ArtCategory.Biome:
                staged["biomeId"] = SyntheticWorldId;
                break;

            case ArtCategory.UiIcon:
            case ArtCategory.CampAsset:
            case ArtCategory.Monster:
            case ArtCategory.Npc:
            case ArtCategory.Character:
            case ArtCategory.Mount:
            case ArtCategory.Boat:
            default:
                break;
        }
    }

    private static JsonObject BuildCatalogFor(ArtCategory category, string id, string displayName, string relativeFile, JsonObject sourceRoot)
    {
        JsonObject catalog = new() { ["schemaVersion"] = 2 };
        string accent = sourceRoot["accentColor"]?.GetValue<string>() ?? "#38BDF8";

        switch (category)
        {
            case ArtCategory.WeaponOrTool:
            case ArtCategory.Armor:
            case ArtCategory.ConsumableOrMaterial:
                catalog["items"] = new JsonArray(new JsonObject { ["itemId"] = SyntheticItemId, ["id"] = id, ["file"] = relativeFile });
                break;

            case ArtCategory.UiIcon:
            case ArtCategory.CampAsset:
                catalog["uiIcons"] = new JsonArray(new JsonObject { ["id"] = id, ["file"] = relativeFile });
                break;

            case ArtCategory.Monster:
                catalog["monsters"] = new JsonArray(new JsonObject
                {
                    ["archetypeId"] = SyntheticEntityId,
                    ["id"] = id,
                    ["title"] = displayName,
                    ["level"] = 10,
                    ["accentColor"] = accent,
                    ["file"] = relativeFile,
                    ["elite"] = true,
                });
                break;

            case ArtCategory.Npc:
                catalog["npcs"] = new JsonArray(new JsonObject
                {
                    ["archetypeId"] = SyntheticEntityId,
                    ["id"] = id,
                    ["title"] = displayName,
                    ["accentColor"] = accent,
                    ["file"] = relativeFile,
                });
                break;

            case ArtCategory.Character:
                catalog["characters"] = new JsonArray(new JsonObject
                {
                    ["id"] = id,
                    ["title"] = displayName,
                    ["accentColor"] = accent,
                    ["file"] = relativeFile,
                });
                break;

            case ArtCategory.Prop:
                catalog["props"] = new JsonArray(new JsonObject { ["propType"] = SyntheticWorldId, ["id"] = id, ["file"] = relativeFile });
                break;

            case ArtCategory.Structure:
                catalog["structures"] = new JsonArray(new JsonObject { ["structureType"] = SyntheticWorldId, ["id"] = id, ["file"] = relativeFile });
                break;

            case ArtCategory.Biome:
                catalog["biomes"] = new JsonArray(new JsonObject { ["biomeId"] = SyntheticWorldId, ["id"] = id, ["file"] = relativeFile });
                break;

            case ArtCategory.Mount:
            case ArtCategory.Boat:
            default:
                break;
        }

        return catalog;
    }

    private static string FolderFor(ArtCategory category) => category switch
    {
        ArtCategory.UiIcon => "ui",
        ArtCategory.CampAsset => "camp",
        ArtCategory.Monster => "monsters",
        ArtCategory.Npc => "npcs",
        ArtCategory.Character => "characters",
        ArtCategory.Prop => "props",
        ArtCategory.Structure => "structures",
        ArtCategory.Biome => "biomes",
        ArtCategory.WeaponOrTool or ArtCategory.Armor or ArtCategory.ConsumableOrMaterial or ArtCategory.Mount or ArtCategory.Boat or _ => "items",
    };

    private static void PaintSilhouette(JsonObject root)
    {
        Dictionary<string, string> origPalette = new(StringComparer.Ordinal);
        if (root["palette"] is JsonObject palette)
        {
            foreach (KeyValuePair<string, JsonNode?> kv in palette)
            {
                origPalette[kv.Key] = kv.Value?.GetValue<string>() ?? "#FFFFFF";
                palette[kv.Key] = "#0A0E17";
            }
        }

        if (root["look"] is JsonObject look)
        {
            look["skin"] = "#0A0E17";
            look["skinShadow"] = "#0A0E17";
            look["hair"] = "#0A0E17";
            look["hairHighlight"] = "#0A0E17";
            look["iris"] = "#0A0E17";
        }

        PaintShapeArray(root["shapes"] as JsonArray, origPalette);
        PaintShapeArray(root["groundShapes"] as JsonArray, origPalette);
        PaintShapeArray(root["openShapes"] as JsonArray, origPalette);
        PaintShapeArray(root["northShapes"] as JsonArray, origPalette);
        PaintShapeArray(root["eastShapes"] as JsonArray, origPalette);
        PaintShapeArray(root["westShapes"] as JsonArray, origPalette);
        PaintShapeArray(root["canopyShapes"] as JsonArray, origPalette);
        PaintShapeArray(root["remnantShapes"] as JsonArray, origPalette);

        if (root["canopyVariants"] is JsonArray variants)
        {
            foreach (JsonNode? v in variants)
            {
                PaintShapeArray(v as JsonArray, origPalette);
            }
        }
    }

    private static void PaintShapeArray(JsonArray? shapes, Dictionary<string, string> origPalette)
    {
        if (shapes is null)
        {
            return;
        }

        for (int i = shapes.Count - 1; i >= 0; i--)
        {
            if (shapes[i] is not JsonObject shape)
            {
                continue;
            }

            string rawColor = shape["color"]?.GetValue<string>() ?? "#FFFFFF";
            if (rawColor.StartsWith('$') && origPalette.TryGetValue(rawColor[1..], out string? resolved))
            {
                rawColor = resolved;
            }

            if (IsTranslucentHex(rawColor))
            {
                shapes.RemoveAt(i);
                continue;
            }

            shape["color"] = "#0A0E17";
            shape["shade"] = 0.0;
            if (shape["outlineColor"] is not null)
            {
                shape["outlineColor"] = "#0A0E17";
            }
        }
    }

    private static bool IsTranslucentHex(string hex)
    {
        string clean = hex.TrimStart('#');
        return clean.Length == 8 && int.TryParse(clean[6..8], System.Globalization.NumberStyles.HexNumber, null, out int alpha) && alpha < 90;
    }

    private static void CopyAnimationsFromIfNeeded(string artRoot, string folder, string sourcePath, JsonObject staged, string destDir)
    {
        string? animFrom = staged["animationsFrom"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(animFrom))
        {
            return;
        }

        string fileName = Path.GetFileName(animFrom);
        string? srcDir = Path.GetDirectoryName(sourcePath);
        string? srcFile = !string.IsNullOrEmpty(srcDir) ? Path.Combine(srcDir, animFrom) : null;
        if (srcFile is null || !File.Exists(srcFile))
        {
            string relativeToArtFolder = Path.GetFullPath(Path.Combine(artRoot, folder, animFrom));
            if (File.Exists(relativeToArtFolder))
            {
                srcFile = relativeToArtFolder;
            }
            else
            {
                string fallback = Path.Combine(artRoot, folder, fileName);
                if (File.Exists(fallback))
                {
                    srcFile = fallback;
                }
            }
        }

        if (srcFile is not null && File.Exists(srcFile))
        {
            File.Copy(srcFile, Path.Combine(destDir, fileName), overwrite: true);
            staged["animationsFrom"] = fileName;
        }
    }

    private static void DeleteDirectoryQuietly(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }
}
