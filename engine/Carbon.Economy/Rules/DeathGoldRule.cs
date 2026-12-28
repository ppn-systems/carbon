// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>Gold lost at death (<c>economy.json</c> <c>deathPenalty</c>): the share, the floor and the cap alike.</summary>
internal sealed class DeathGoldRule(double factor) : IDocumentRule
{
    public string Document => "economy";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents)
    {
        JsonNode? penalty = root["deathPenalty"];
        DocumentNumbers.ScaleWhole(penalty, "dropPercent", factor);
        if (penalty?["dropPercent"] is JsonValue percent && percent.TryGetValue(out long share) && share > 100L)
        {
            penalty["dropPercent"] = JsonValue.Create(100L);
        }

        DocumentNumbers.ScaleWhole(penalty, "floorGoldPerLevel", factor);
        DocumentNumbers.ScaleWhole(penalty, "capGoldPerLevel", factor);
    }
}
