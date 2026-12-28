// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>
/// The chance of rare and better drops (<c>loot.json</c>). In each table the weights are rewritten so that the share of
/// the rare entries is exactly <paramref name="factor"/> times what it was; a signature piece's chance is multiplied.
/// </summary>
internal sealed class RareDropRule(double factor) : IDocumentRule
{
    // The factor as a fraction of whole numbers, so that the new weights stay whole.
    private const long Parts = 100L;

    private static readonly HashSet<string> s_rare = new(StringComparer.Ordinal) { "rare", "epic", "legendary" };

    public string Document => "loot";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents)
    {
        HashSet<string> rare = RareItems(documents);
        foreach (JsonNode? table in root["tables"]?.AsArray() ?? [])
        {
            if (table is JsonObject node)
            {
                this.Reweigh(node, rare);
                if (node["signature"] is JsonObject signature)
                {
                    DocumentNumbers.ScaleWhole(signature, "chancePpm", factor, floor: 1L);
                }
            }
        }
    }

    private void Reweigh(JsonObject table, HashSet<string> rare)
    {
        JsonArray entries = table["entries"]?.AsArray() ?? [];
        long nothing = Weight(table, "nothingWeight");
        long total = nothing;
        long wanted = 0L;
        foreach (JsonNode? entry in entries)
        {
            long weight = Weight(entry, "weight");
            total += weight;
            wanted += IsRare(entry, rare) ? weight : 0L;
        }

        long up = (long)Math.Round(factor * Parts);
        long rest = total - wanted;
        // Nothing rare to raise, or nothing else to take the share from.
        if (wanted == 0L || rest == 0L || up * wanted >= Parts * total)
        {
            return;
        }

        // Rare: share × factor. The others: what is left over, in the proportion they had.
        long rareScale = up * rest;
        long restScale = (Parts * total) - (up * wanted);
        foreach (JsonNode? entry in entries)
        {
            entry!["weight"] = JsonValue.Create(Weight(entry, "weight") * (IsRare(entry, rare) ? rareScale : restScale));
        }

        table["nothingWeight"] = JsonValue.Create(nothing * restScale);
    }

    private static bool IsRare(JsonNode? entry, HashSet<string> rare) =>
        entry?["item"] is JsonValue item && item.TryGetValue(out string? code) && rare.Contains(code);

    private static long Weight(JsonNode? owner, string key) =>
        owner?[key] is JsonValue value && value.TryGetValue(out long weight) ? weight : 0L;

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
            if (item.TryGetProperty("rarity", out JsonElement rarity) && s_rare.Contains(rarity.GetString() ?? string.Empty))
            {
                _ = codes.Add(item.GetProperty("code").GetString() ?? string.Empty);
            }
        }

        return codes;
    }
}
