// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>How long food keeps (<c>food.json</c> <c>spoilSeconds</c>), no longer than a food may keep at all.</summary>
internal sealed class FoodKeepingRule(double factor) : IDocumentRule
{
    // FoodCatalog.MaxSpoilSeconds, which lies above this layer.
    private const double MaxSpoilSeconds = 7d * 24d * 3600d;

    public string Document => "food";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents)
    {
        foreach (JsonNode? food in root.AsArray())
        {
            if (food is JsonObject node && node["spoilSeconds"] is JsonValue value && value.TryGetValue(out double seconds))
            {
                node["spoilSeconds"] = JsonValue.Create(Math.Min(seconds * factor, MaxSpoilSeconds));
            }
        }
    }
}
