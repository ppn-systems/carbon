// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carbon.Configuration.Catalog;

namespace Carbon.Configuration.Modding;

/// <summary>
/// AOT-safe, reflection-free JSON structural merger applying Tier 1 community mod <c>config/*.json</c> patches
/// on top of base server config documents (ADR-069).
/// </summary>
public static class ConfigJsonMerger
{
    private const string ReplaceMarker = "$replace";
    private const string RemoveMarker = "$remove";
    private const string AppendMarker = "$append";

    /// <summary>
    /// Merges <paramref name="overlayUtf8"/> onto <paramref name="baseUtf8"/> for <paramref name="documentName"/>
    /// and returns canonicalized UTF-8 JSON bytes ready for <see cref="ConfigCatalog"/>.
    /// </summary>
    public static byte[] Merge(ReadOnlySpan<byte> baseUtf8, ReadOnlySpan<byte> overlayUtf8, string documentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);
        JsonNode? baseNode = baseUtf8.IsEmpty ? null : JsonNode.Parse(baseUtf8);
        JsonNode? overlayNode = JsonNode.Parse(overlayUtf8)
            ?? throw new InvalidDataException($"Mod overlay for '{documentName}.json' parsed to null.");

        JsonNode merged = MergeNodes(baseNode, overlayNode, documentName, arrayPropertyName: null, grandParentName: null);
        return SerializeNode(merged);
    }

    private static JsonNode MergeNodes(
        JsonNode? baseNode,
        JsonNode overlayNode,
        string documentName,
        string? arrayPropertyName,
        string? grandParentName)
    {
        if (overlayNode is JsonObject overlayObj)
        {
            if (TryGetBoolMarker(overlayObj, ReplaceMarker))
            {
                JsonObject replacement = (JsonObject)overlayObj.DeepClone();
                _ = replacement.Remove(ReplaceMarker);
                return replacement;
            }

            if (baseNode is JsonArray baseArray && TryGetAppendArray(overlayObj, out JsonArray? appendItems))
            {
                JsonArray combined = (JsonArray)baseArray.DeepClone();
                for (int i = 0; i < appendItems!.Count; i++)
                {
                    if (appendItems[i] is JsonNode item)
                    {
                        combined.Add(item.DeepClone());
                    }
                }

                return combined;
            }

            if (baseNode is JsonObject baseObj)
            {
                return MergeObjects(baseObj, overlayObj, documentName, grandParentName);
            }

            return overlayObj.DeepClone();
        }

        if (overlayNode is JsonArray overlayArr)
        {
            if (baseNode is JsonArray baseArr)
            {
                return MergeArrays(baseArr, overlayArr, documentName, arrayPropertyName, grandParentName);
            }

            return overlayArr.DeepClone();
        }

        return overlayNode.DeepClone();
    }

    private static JsonObject MergeObjects(
        JsonObject baseObj,
        JsonObject overlayObj,
        string documentName,
        string? grandParentName)
    {
        JsonObject result = (JsonObject)baseObj.DeepClone();
        foreach (KeyValuePair<string, JsonNode?> kvp in overlayObj)
        {
            if (kvp.Value is null)
            {
                _ = result.Remove(kvp.Key);
                continue;
            }

            if (result.TryGetPropertyValue(kvp.Key, out JsonNode? existing) && existing is not null)
            {
                result[kvp.Key] = MergeNodes(existing, kvp.Value, documentName, kvp.Key, grandParentName ?? kvp.Key);
            }
            else
            {
                result[kvp.Key] = kvp.Value.DeepClone();
            }
        }

        return result;
    }

    private static JsonArray MergeArrays(
        JsonArray baseArray,
        JsonArray overlayArray,
        string documentName,
        string? propertyName,
        string? grandParentName)
    {
        JsonArray result = (JsonArray)baseArray.DeepClone();
        string? keyMode = ResolveArrayKeyMode(documentName, propertyName, grandParentName);
        if (keyMode is null)
        {
            // Positional / primitive arrays are appended unless an object parent uses "$replace": true.
            for (int i = 0; i < overlayArray.Count; i++)
            {
                result.Add(overlayArray[i]?.DeepClone());
            }

            return result;
        }

        Dictionary<string, int> indexByKey = new(result.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < result.Count; i++)
        {
            if (result[i] is JsonObject item && TryExtractElementKey(item, keyMode, out string key))
            {
                indexByKey[key] = i;
            }
        }

        for (int i = 0; i < overlayArray.Count; i++)
        {
            if (overlayArray[i] is not JsonObject overlayItem)
            {
                result.Add(overlayArray[i]?.DeepClone());
                continue;
            }

            bool isRemove = TryGetBoolMarker(overlayItem, RemoveMarker);
            if (!TryExtractElementKey(overlayItem, keyMode, out string key))
            {
                if (!isRemove)
                {
                    result.Add(overlayItem.DeepClone());
                }

                continue;
            }

            if (isRemove)
            {
                if (indexByKey.TryGetValue(key, out int removeIdx))
                {
                    result.RemoveAt(removeIdx);
                    RebuildKeyIndex(result, keyMode, indexByKey);
                }

                continue;
            }

            if (indexByKey.TryGetValue(key, out int existingIdx) && result[existingIdx] is JsonObject existingItem)
            {
                string nextParent = propertyName is "spawnTables" or "waterSpawnTables" ? propertyName : (grandParentName ?? propertyName ?? documentName);
                result[existingIdx] = MergeObjects(existingItem, overlayItem, documentName, nextParent);
            }
            else
            {
                JsonObject added = (JsonObject)overlayItem.DeepClone();
                _ = added.Remove(ReplaceMarker);
                indexByKey[key] = result.Count;
                result.Add((JsonNode)added);
            }
        }

        return result;
    }

    private static void RebuildKeyIndex(JsonArray array, string keyMode, Dictionary<string, int> indexByKey)
    {
        indexByKey.Clear();
        for (int i = 0; i < array.Count; i++)
        {
            if (array[i] is JsonObject item && TryExtractElementKey(item, keyMode, out string key))
            {
                indexByKey[key] = i;
            }
        }
    }

    private static string? ResolveArrayKeyMode(string documentName, string? propertyName, string? grandParentName)
    {
        if (propertyName is null)
        {
            return documentName == "food" ? "itemId" : null;
        }

        return propertyName switch
        {
            "items" or "skills" or "recipes" or "races" => "id|code",
            "monsters" or "tables" or "profiles" or "families" => "id",
            "fuels" => "itemCode|id",
            "effects" or "enchants" => "key|id",
            "monsterProcs" => "monster+effect",
            "structures" => "id|type",
            "worlds" => "worldId",
            "npcs" => "archetypeId|code",
            "spawnTables" => "biome",
            "waterSpawnTables" => "tier",
            "landBossLairs" => "boss|id",
            "entries" when grandParentName is "spawnTables" or "waterSpawnTables" => "monster",
            _ => null,
        };
    }

    private static bool TryExtractElementKey(JsonObject obj, string keyMode, out string key)
    {
        switch (keyMode)
        {
            case "id|code":
                return TryReadScalar(obj, "id", out key) || TryReadScalar(obj, "code", out key);
            case "itemCode|id":
                return TryReadScalar(obj, "itemCode", out key) || TryReadScalar(obj, "id", out key);
            case "key|id":
                return TryReadScalar(obj, "key", out key) || TryReadScalar(obj, "id", out key);
            case "id|type":
                return TryReadScalar(obj, "id", out key) || TryReadScalar(obj, "type", out key);
            case "archetypeId|code":
                return TryReadScalar(obj, "archetypeId", out key) || TryReadScalar(obj, "code", out key);
            case "boss|id":
                return TryReadScalar(obj, "boss", out key) || TryReadScalar(obj, "id", out key);
            case "monster+effect":
                if (TryReadScalar(obj, "monster", out string m) && TryReadScalar(obj, "effect", out string e))
                {
                    key = $"{m}|{e}";
                    return true;
                }

                key = string.Empty;
                return false;
            default:
                return TryReadScalar(obj, keyMode, out key);
        }
    }

    private static bool TryReadScalar(JsonObject obj, string prop, out string value)
    {
        if (obj.TryGetPropertyValue(prop, out JsonNode? node) && node is JsonValue jv)
        {
            value = jv.ToString();
            return !string.IsNullOrEmpty(value);
        }

        value = string.Empty;
        return false;
    }

    private static bool TryGetBoolMarker(JsonObject obj, string marker) =>
        obj.TryGetPropertyValue(marker, out JsonNode? node) &&
        node is JsonValue jv &&
        jv.TryGetValue(out bool flag) &&
        flag;

    private static bool TryGetAppendArray(JsonObject obj, out JsonArray? array)
    {
        if (obj.Count == 1 && obj.TryGetPropertyValue(AppendMarker, out JsonNode? node) && node is JsonArray arr)
        {
            array = arr;
            return true;
        }

        array = null;
        return false;
    }

    private static byte[] SerializeNode(JsonNode node)
    {
        ArrayBufferWriter<byte> buffer = new(4096);
        using (Utf8JsonWriter writer = new(buffer, new JsonWriterOptions { Indented = false }))
        {
            node.WriteTo(writer);
        }

        return buffer.WrittenSpan.ToArray();
    }
}
