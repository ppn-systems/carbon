// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;

namespace Carbon.Configuration.Catalog;

/// <summary>
/// The entries of config documents that only a singleplayer world has (ADR-201): a list entry with
/// <c>"singleplayerOnly": true</c>. A public server takes them out before it reads or serves a document, so neither it nor
/// its clients have them. What the shipped file marks stays out whatever a mod says of it.
/// </summary>
public static class SingleplayerOnlyEntries
{
    /// <summary>The mark of such an entry.</summary>
    public const string Mark = "singleplayerOnly";

    private static readonly string[] s_identities = ["id", "code"];

    /// <summary>
    /// Takes those entries out of <paramref name="documents"/>, the merged documents by name; a document that holds none
    /// keeps its bytes. <paramref name="shippedDirectory"/> holds the shipped files, without any mod.
    /// </summary>
    public static void OmitFrom(IDictionary<string, byte[]> documents, string shippedDirectory)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentException.ThrowIfNullOrWhiteSpace(shippedDirectory);
        foreach (string name in (List<string>)[.. documents.Keys])
        {
            HashSet<string> shipped = ShippedMarks(Path.Combine(shippedDirectory, name + ".json"));
            if (shipped.Count == 0 && !Mentions(documents[name]))
            {
                continue;
            }

            JsonNode? document = JsonNode.Parse(documents[name]);
            if (Prune(document, shipped))
            {
                documents[name] = Encoding.UTF8.GetBytes(document!.ToJsonString());
            }
        }
    }

    private static bool Mentions(byte[] utf8Json) => utf8Json.AsSpan().IndexOf("\"singleplayerOnly\""u8) >= 0;

    // The ids and codes of what the shipped file marks.
    private static HashSet<string> ShippedMarks(string file)
    {
        HashSet<string> marks = new(StringComparer.Ordinal);
        if (File.Exists(file))
        {
            byte[] bytes = File.ReadAllBytes(file);
            if (Mentions(bytes))
            {
                Collect(JsonNode.Parse(bytes), marks);
            }
        }

        return marks;
    }

    private static void Collect(JsonNode? node, HashSet<string> marks)
    {
        if (node is JsonArray list)
        {
            foreach (JsonNode? entry in list)
            {
                if (IsMarked(entry))
                {
                    marks.UnionWith(Identities((JsonObject)entry!));
                }

                Collect(entry, marks);
            }
        }
        else if (node is JsonObject members)
        {
            foreach ((_, JsonNode? member) in members)
            {
                Collect(member, marks);
            }
        }
    }

    private static bool Prune(JsonNode? node, HashSet<string> shipped)
    {
        bool pruned = false;
        if (node is JsonArray list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (IsMarked(list[i]) || (list[i] is JsonObject entry && shipped.Overlaps(Identities(entry))))
                {
                    list.RemoveAt(i);
                    pruned = true;
                }
                else
                {
                    pruned |= Prune(list[i], shipped);
                }
            }
        }
        else if (node is JsonObject members)
        {
            foreach ((_, JsonNode? member) in members)
            {
                pruned |= Prune(member, shipped);
            }
        }

        return pruned;
    }

    private static IEnumerable<string> Identities(JsonObject entry)
    {
        foreach (string property in s_identities)
        {
            if (entry.TryGetPropertyValue(property, out JsonNode? value) && value is JsonValue)
            {
                yield return property + ":" + value.ToJsonString();
            }
        }
    }

    private static bool IsMarked(JsonNode? entry) =>
        entry is JsonObject members && members.TryGetPropertyValue(Mark, out JsonNode? mark) &&
        mark is JsonValue value && value.TryGetValue(out bool marked) && marked;
}
