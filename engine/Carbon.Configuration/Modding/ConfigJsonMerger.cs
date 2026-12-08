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
/// on top of base server config documents using a pluggable <see cref="IConfigMergeKeyPolicy"/> (ADR-069).
/// </summary>
public static class ConfigJsonMerger
{
    private const string ReplaceMarker = "$replace";
    private const string RemoveMarker = "$remove";
    private const string AppendMarker = "$append";

    /// <summary>
    /// Merges <paramref name="overlayUtf8"/> onto <paramref name="baseUtf8"/> for <paramref name="documentName"/>
    /// using <see cref="DefaultConfigMergeKeyPolicy.Instance"/> and returns canonicalized UTF-8 JSON bytes ready for
    /// <see cref="ConfigCatalog"/>.
    /// </summary>
    public static byte[] Merge(ReadOnlySpan<byte> baseUtf8, ReadOnlySpan<byte> overlayUtf8, string documentName) =>
        Merge(baseUtf8, overlayUtf8, documentName, DefaultConfigMergeKeyPolicy.Instance);

    /// <summary>
    /// Merges <paramref name="overlayUtf8"/> onto <paramref name="baseUtf8"/> for <paramref name="documentName"/>
    /// using <paramref name="keyPolicy"/> and returns canonicalized UTF-8 JSON bytes ready for <see cref="ConfigCatalog"/>.
    /// </summary>
    public static byte[] Merge(
        ReadOnlySpan<byte> baseUtf8,
        ReadOnlySpan<byte> overlayUtf8,
        string documentName,
        IConfigMergeKeyPolicy keyPolicy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);
        ArgumentNullException.ThrowIfNull(keyPolicy);

        JsonNode? baseNode = baseUtf8.IsEmpty ? null : JsonNode.Parse(baseUtf8);
        JsonNode? overlayNode = JsonNode.Parse(overlayUtf8)
            ?? throw new InvalidDataException($"Mod overlay for '{documentName}.json' parsed to null.");

        JsonNode merged = MergeNodes(
            baseNode,
            overlayNode,
            documentName,
            keyPolicy,
            parentPropertyName: null,
            propertyName: null);
        return SerializeNode(merged);
    }

    private static JsonNode MergeNodes(
        JsonNode? baseNode,
        JsonNode overlayNode,
        string documentName,
        IConfigMergeKeyPolicy keyPolicy,
        string? parentPropertyName,
        string? propertyName)
    {
        if (overlayNode is JsonObject overlayObj)
        {
            if (TryGetBoolMarker(overlayObj, ReplaceMarker))
            {
                return StripReplaceMarker(overlayObj);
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
                return MergeObjects(baseObj, overlayObj, documentName, keyPolicy, propertyName);
            }

            return overlayObj.DeepClone();
        }

        if (overlayNode is JsonArray overlayArr)
        {
            if (baseNode is JsonArray baseArr)
            {
                return MergeArrays(baseArr, overlayArr, documentName, keyPolicy, parentPropertyName, propertyName);
            }

            return overlayArr.DeepClone();
        }

        return overlayNode.DeepClone();
    }

    private static JsonObject MergeObjects(
        JsonObject baseObj,
        JsonObject overlayObj,
        string documentName,
        IConfigMergeKeyPolicy keyPolicy,
        string? ownerPropertyName)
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
                result[kvp.Key] = MergeNodes(
                    existing,
                    kvp.Value,
                    documentName,
                    keyPolicy,
                    parentPropertyName: ownerPropertyName,
                    propertyName: kvp.Key);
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
        IConfigMergeKeyPolicy keyPolicy,
        string? parentPropertyName,
        string? propertyName)
    {
        JsonArray result = (JsonArray)baseArray.DeepClone();
        if (!keyPolicy.TryResolveArrayKey(documentName, parentPropertyName, propertyName, out JsonArrayKeySelector selector))
        {
            // Positional / primitive arrays are appended unless an object parent uses "$replace": true.
            for (int i = 0; i < overlayArray.Count; i++)
            {
                result.Add(overlayArray[i]?.DeepClone());
            }

            return result;
        }

        Dictionary<string, int> indexByKey = new(result.Count, StringComparer.OrdinalIgnoreCase);
        RebuildKeyIndex(result, selector, indexByKey);

        for (int i = 0; i < overlayArray.Count; i++)
        {
            if (overlayArray[i] is not JsonObject overlayItem)
            {
                result.Add(overlayArray[i]?.DeepClone());
                continue;
            }

            bool isRemove = TryGetBoolMarker(overlayItem, RemoveMarker);
            if (!selector.TryExtractKey(overlayItem, out string key))
            {
                if (!isRemove)
                {
                    result.Add(StripReplaceMarker(overlayItem));
                }

                continue;
            }

            if (isRemove)
            {
                if (indexByKey.TryGetValue(key, out int removeIdx))
                {
                    result.RemoveAt(removeIdx);
                    RebuildKeyIndex(result, selector, indexByKey);
                }

                continue;
            }

            if (indexByKey.TryGetValue(key, out int existingIdx) && result[existingIdx] is JsonObject existingItem)
            {
                result[existingIdx] = TryGetBoolMarker(overlayItem, ReplaceMarker)
                    ? StripReplaceMarker(overlayItem)
                    : MergeObjects(existingItem, overlayItem, documentName, keyPolicy, propertyName);
            }
            else
            {
                indexByKey[key] = result.Count;
                result.Add(StripReplaceMarker(overlayItem));
            }
        }

        return result;
    }

    private static JsonNode StripReplaceMarker(JsonObject source)
    {
        JsonObject clone = (JsonObject)source.DeepClone();
        _ = clone.Remove(ReplaceMarker);
        return clone;
    }

    private static void RebuildKeyIndex(JsonArray array, JsonArrayKeySelector selector, Dictionary<string, int> indexByKey)
    {
        indexByKey.Clear();
        for (int i = 0; i < array.Count; i++)
        {
            if (array[i] is JsonObject item && selector.TryExtractKey(item, out string key))
            {
                indexByKey[key] = i;
            }
        }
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
