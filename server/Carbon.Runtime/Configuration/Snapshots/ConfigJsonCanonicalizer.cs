// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Carbon.Runtime.Configuration.Snapshots;

/// <summary>
/// Validates a config file as strict JSON and rewrites it in canonical form (no insignificant whitespace,
/// one escaping policy, no BOM), so formatting-only edits do not change the content hash.
/// Property order is preserved: it is part of the document. A list holds no <c>null</c>: nullable annotations cannot
/// refuse one, and every loader reads each entry as a value.
/// </summary>
public static class ConfigJsonCanonicalizer
{
    private static readonly JsonDocumentOptions s_readOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        AllowDuplicateProperties = false,
        MaxDepth = 64,
    };

    private static readonly JsonWriterOptions s_writeOptions = new()
    {
        Indented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        SkipValidation = false,
    };

    /// <summary>Canonicalizes <paramref name="utf8Json"/>.</summary>
    /// <param name="utf8Json">Raw file bytes (an optional UTF-8 BOM is ignored).</param>
    /// <returns>Canonical UTF-8 JSON bytes.</returns>
    /// <exception cref="InvalidDataException">Thrown when the input is not strict JSON or a list holds <c>null</c>.</exception>
    public static byte[] Canonicalize(ReadOnlySpan<byte> utf8Json)
    {
        ReadOnlySpan<byte> bom = [0xEF, 0xBB, 0xBF];
        if (utf8Json.StartsWith(bom))
        {
            utf8Json = utf8Json[bom.Length..];
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(utf8Json.ToArray(), s_readOptions);
            RequireNoNullInLists(document.RootElement, "$");
            ArrayBufferWriter<byte> buffer = new(utf8Json.Length);
            using (Utf8JsonWriter writer = new(buffer, s_writeOptions))
            {
                document.RootElement.WriteTo(writer);
            }

            return buffer.WrittenSpan.ToArray();
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid JSON: {ex.Message}", ex);
        }
    }

    private static void RequireNoNullInLists(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                RequireNoNullInLists(property.Value, $"{path}.{property.Name}");
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            int index = 0;
            foreach (JsonElement item in element.EnumerateArray())
            {
                string at = $"{path}[{index++}]";
                if (item.ValueKind == JsonValueKind.Null)
                {
                    throw new InvalidDataException($"A list holds null at {at}.");
                }

                RequireNoNullInLists(item, at);
            }
        }
    }
}
