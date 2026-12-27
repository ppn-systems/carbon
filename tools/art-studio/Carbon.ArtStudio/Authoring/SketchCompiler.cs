// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Carbon.ArtStudio.Authoring;

/// <summary>Compiles <c>*.sketch.json</c> blueprints into clean, convex <c>*.cvg.json</c> files.</summary>
internal static class SketchCompiler
{
    public static string CompileFile(string sketchPath, string outputDir)
    {
        string text = File.ReadAllText(sketchPath);
        JsonObject root = JsonNode.Parse(text)?.AsObject()
            ?? throw new InvalidDataException($"Expected JSON object in '{sketchPath}'.");

        ExpandPropertyArray(root, "shapes");
        ExpandPropertyArray(root, "groundShapes");
        ExpandPropertyArray(root, "openShapes");
        ExpandPropertyArray(root, "northShapes");
        ExpandPropertyArray(root, "eastShapes");
        ExpandPropertyArray(root, "westShapes");
        ExpandPropertyArray(root, "canopyShapes");
        ExpandPropertyArray(root, "remnantShapes");

        if (root["canopyVariants"] is JsonArray variants)
        {
            for (int i = 0; i < variants.Count; i++)
            {
                if (variants[i] is JsonArray varShapes)
                {
                    JsonArray expanded = [];
                    SketchPrimitives.ExpandArray(varShapes, expanded);
                    variants[i] = expanded;
                }
            }
        }

        if (root["detailVariants"] is JsonArray details)
        {
            foreach (JsonNode? d in details)
            {
                if (d is JsonObject detailObj)
                {
                    ExpandPropertyArray(detailObj, "shapes");
                }
            }
        }

        _ = Directory.CreateDirectory(outputDir);
        string fileName = Path.GetFileName(sketchPath);
        string stem = fileName.EndsWith(".sketch.json", StringComparison.OrdinalIgnoreCase)
            ? fileName[..^".sketch.json".Length]
            : Path.GetFileNameWithoutExtension(fileName);
        string outName = fileName.EndsWith(".sketch.json", StringComparison.OrdinalIgnoreCase)
            ? stem + ".cvg.json"
            : fileName;
        string outPath = Path.Combine(outputDir, outName);

        EmitRideSidecarIfNeeded(root, outputDir, stem);
        NormalizeBlueprintMetadata(root);

        File.WriteAllText(outPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        _ = GeometryNormalizer.NormalizeFile(outPath);
        return outPath;
    }

    private static void NormalizeBlueprintMetadata(JsonObject root)
    {
        string? category = root["category"] is JsonValue catVal && catVal.TryGetValue(out string? cat) ? cat : null;
        _ = root.Remove("category");

        if (root["structureId"] is JsonNode sid)
        {
            if (root["structureType"] is null)
            {
                root["structureType"] = sid.DeepClone();
            }

            _ = root.Remove("structureId");
        }

        if (root["propId"] is JsonNode pid)
        {
            if (root["propType"] is null)
            {
                root["propType"] = pid.DeepClone();
            }

            _ = root.Remove("propId");
        }

        if (string.Equals(category, "props", StringComparison.OrdinalIgnoreCase) &&
            root["canopyShapes"] is not null &&
            root["hasCanopy"] is null)
        {
            root["hasCanopy"] = true;
        }

        if (root["name"] is JsonNode nameNode)
        {
            if (category is "items" or "ui" or "camp" or "props" or "structures" or "biomes" && root["displayName"] is null)
            {
                root["displayName"] = nameNode.DeepClone();
            }

            _ = root.Remove("name");
        }

        _ = root.Remove("monsterId");
        _ = root.Remove("npcId");
        _ = root.Remove("solidRadius");
        _ = root.Remove("canChop");

        if (category is "monsters" or "npcs" or "mounts" or "boats" || root["bonePivots"] is not null)
        {
            _ = root.Remove("itemId");
            _ = root.Remove("seat");
            _ = root.Remove("rideDrive");
            _ = root.Remove("length");
            _ = root.Remove("beam");
            _ = root.Remove("shadowRadius");
            _ = root.Remove("displayName");
        }

        if (root["palette"] is JsonObject palObj)
        {
            StripDollarKeys(palObj);
        }

        if (root["paletteVariants"] is JsonArray variants)
        {
            for (int i = 0; i < variants.Count; i++)
            {
                if (variants[i] is not JsonObject varObj)
                {
                    continue;
                }

                if (varObj["colors"] is JsonObject colorsObj)
                {
                    JsonObject flat = JsonNode.Parse(colorsObj.ToJsonString())!.AsObject();
                    StripDollarKeys(flat);
                    variants[i] = flat;
                }
                else
                {
                    StripDollarKeys(varObj);
                }
            }
        }

        if (root["lights"] is JsonArray lights)
        {
            foreach (JsonNode? lightNode in lights)
            {
                if (lightNode is not JsonObject lightObj)
                {
                    continue;
                }

                if (lightObj["x"] is JsonNode lx && lightObj["offsetX"] is null)
                {
                    lightObj["offsetX"] = lx.DeepClone();
                }

                if (lightObj["y"] is JsonNode ly && lightObj["offsetY"] is null)
                {
                    lightObj["offsetY"] = ly.DeepClone();
                }

                _ = lightObj.Remove("x");
                _ = lightObj.Remove("y");
                _ = lightObj.Remove("bone");
            }
        }

        if (root["bonePivots"] is JsonObject pivots)
        {
            List<string> keys = [.. pivots.Select(kv => kv.Key)];
            foreach (string key in keys)
            {
                JsonNode? val = pivots[key];
                if (val is JsonArray pair && pair.Count >= 2)
                {
                    val = new JsonObject
                    {
                        ["x"] = pair[0]?.DeepClone() ?? 0,
                        ["y"] = pair[1]?.DeepClone() ?? 0,
                    };
                    pivots[key] = val;
                }

                string canonical = CanonicalBoneName(key);
                if (!string.Equals(canonical, key, StringComparison.Ordinal) && val is not null)
                {
                    pivots[canonical] = val.DeepClone();
                    _ = pivots.Remove(key);
                }
            }
        }

        if (root["shapes"] is JsonArray shapes)
        {
            foreach (JsonNode? sNode in shapes)
            {
                if (sNode is JsonObject sObj && sObj["bone"] is JsonValue bv && bv.TryGetValue(out string? bStr))
                {
                    string canonical = CanonicalBoneName(bStr);
                    if (!string.Equals(canonical, bStr, StringComparison.Ordinal))
                    {
                        sObj["bone"] = canonical;
                    }
                }
            }
        }

        if (root["animations"] is JsonObject anims)
        {
            NormalizeAnimations(anims);
        }
    }

    private static void EmitRideSidecarIfNeeded(JsonObject root, string outputDir, string stem)
    {
        if (stem.EndsWith("_front", StringComparison.OrdinalIgnoreCase) || root["seat"] is not JsonObject seatObj)
        {
            return;
        }

        JsonObject normalizedSeat = new();
        foreach (KeyValuePair<string, JsonNode?> kv in seatObj)
        {
            if (kv.Value is JsonArray pair && pair.Count >= 2)
            {
                normalizedSeat[kv.Key] = new JsonObject
                {
                    ["x"] = pair[0]?.DeepClone() ?? 0,
                    ["y"] = pair[1]?.DeepClone() ?? 0,
                };
            }
            else if (kv.Value is not null)
            {
                normalizedSeat[kv.Key] = kv.Value.DeepClone();
            }
        }

        string rawDrive = root["rideDrive"] is JsonValue dv && dv.TryGetValue(out string? ds) ? ds : "gallop";
        string drive = rawDrive.ToLowerInvariant() switch
        {
            "legs" => "gallop",
            "wake" => "sail",
            _ => rawDrive,
        };

        JsonObject sidecar = new()
        {
            ["seat"] = normalizedSeat,
            ["drive"] = drive,
        };

        if (root["length"] is JsonNode lenNode)
        {
            sidecar["length"] = lenNode.DeepClone();
        }

        if (root["beam"] is JsonNode beamNode)
        {
            sidecar["beam"] = beamNode.DeepClone();
        }

        if (root["shadowRadius"] is JsonNode srNode)
        {
            sidecar["shadowRadius"] = srNode.DeepClone();
        }

        string sidecarPath = Path.Combine(outputDir, stem + ".ride.json");
        File.WriteAllText(sidecarPath, sidecar.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }

    private static void StripDollarKeys(JsonObject obj)
    {
        List<string> keys = [.. obj.Select(kv => kv.Key)];
        foreach (string key in keys)
        {
            if (key.StartsWith('$') && obj[key] is JsonNode val)
            {
                obj[key[1..]] = val.DeepClone();
                _ = obj.Remove(key);
            }
        }
    }

    private static string CanonicalBoneName(string name) => name switch
    {
        "leg_left" => "legLeft",
        "leg_right" => "legRight",
        "arm_back" => "armBack",
        "arm_front" => "armFront",
        _ => name,
    };

    private static void NormalizeAnimations(JsonObject anims)
    {
        foreach (KeyValuePair<string, JsonNode?> kv in anims)
        {
            if (kv.Value is not JsonObject clip)
            {
                continue;
            }

            if (clip["phases"] is JsonNode phasesNode)
            {
                if (clip["phaseMarks"] is null)
                {
                    clip["phaseMarks"] = phasesNode.DeepClone();
                }

                _ = clip.Remove("phases");
            }

            if (clip["tracks"] is not JsonObject perBoneTracks)
            {
                continue;
            }

            SortedDictionary<double, JsonObject> byTime = new();
            foreach (KeyValuePair<string, JsonNode?> boneKv in perBoneTracks)
            {
                if (boneKv.Value is not JsonArray frames)
                {
                    continue;
                }

                foreach (JsonNode? frameNode in frames)
                {
                    if (frameNode is not JsonObject frameObj)
                    {
                        continue;
                    }

                    double t = frameObj["t"] is JsonValue tv && tv.TryGetValue(out double td) ? Math.Round(td, 4) : 0.0;
                    if (!byTime.TryGetValue(t, out JsonObject? bonesObj))
                    {
                        bonesObj = new JsonObject();
                        byTime[t] = bonesObj;
                    }

                    JsonObject pose = new();
                    foreach (KeyValuePair<string, JsonNode?> prop in frameObj)
                    {
                        if (!string.Equals(prop.Key, "t", StringComparison.Ordinal) && prop.Value is not null)
                        {
                            pose[prop.Key] = prop.Value.DeepClone();
                        }
                    }

                    bonesObj[CanonicalBoneName(boneKv.Key)] = pose;
                }
            }

            JsonArray trackArray = [];
            foreach (KeyValuePair<double, JsonObject> timeKv in byTime)
            {
                trackArray.Add(new JsonObject
                {
                    ["t"] = timeKv.Key,
                    ["bones"] = timeKv.Value,
                });
            }

            clip["tracks"] = trackArray;
        }
    }

    private static void ExpandPropertyArray(JsonObject obj, string key)
    {
        if (obj[key] is not JsonArray arr)
        {
            return;
        }

        JsonArray expanded = [];
        SketchPrimitives.ExpandArray(arr, expanded);
        obj[key] = expanded;
    }
}
