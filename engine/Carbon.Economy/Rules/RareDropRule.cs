// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>
/// The chance of rare and better drops (<c>loot.json</c>). The document gets the share the roller is to raise and a mark
/// on every entry it raises, since which entries a kill can drop depends on its level; a signature piece's chance is
/// multiplied here.
/// </summary>
internal sealed class RareDropRule(double factor) : IDocumentRule
{
    private const long Certain = 1_000_000L;

    public string Document => "loot";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents)
    {
        HashSet<string> rare = RareItems(documents);
        root["rareSharePercent"] = JsonValue.Create((long)Math.Round(factor * 100d));
        foreach (JsonNode? table in root["tables"]?.AsArray() ?? [])
        {
            if (table is not JsonObject node)
            {
                continue;
            }

            foreach (JsonNode? entry in node["entries"]?.AsArray() ?? [])
            {
                if (IsRare(entry, rare))
                {
                    entry!["rare"] = JsonValue.Create(true);
                }
            }

            if (node["signature"] is JsonObject signature && signature["chancePpm"] is JsonValue ppm && ppm.TryGetValue(out long chance))
            {
                signature["chancePpm"] = JsonValue.Create(Math.Min(Certain, (long)Math.Round(chance * factor, MidpointRounding.AwayFromZero)));
            }
        }
    }

    private static bool IsRare(JsonNode? entry, HashSet<string> rare) =>
        entry?["item"] is JsonValue item && item.TryGetValue(out string? code) && rare.Contains(code);

    private static HashSet<string> RareItems(IReadOnlyDictionary<string, byte[]> documents)
    {
        HashSet<string> codes = new(StringComparer.Ordinal);
        if (!documents.TryGetValue("items", out byte[]? bytes))
        {
            return codes;
        }

        using JsonDocument items = JsonDocument.Parse(bytes);
        foreach (JsonElement item in items.RootElement.GetProperty("items").EnumerateArray())
        {
            if (item.TryGetProperty("rarity", out JsonElement rarity) && rarity.GetString() is "rare" or "epic" or "legendary")
            {
                _ = codes.Add(item.GetProperty("code").GetString() ?? string.Empty);
            }
        }

        return codes;
    }
}
