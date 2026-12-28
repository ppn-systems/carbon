// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>
/// How long trees and props take to come back (<c>props.json</c> <c>regrowSeconds</c> and the tree stages' <c>seconds</c>).
/// </summary>
internal sealed class PropGrowthRule(double factor) : IDocumentRule
{
    public string Document => "props";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents)
    {
        if (root["regrowSeconds"] is JsonObject regrow)
        {
            string[] kinds = new string[regrow.Count];
            ((IDictionary<string, JsonNode?>)regrow).Keys.CopyTo(kinds, 0);
            foreach (string kind in kinds)
            {
                DocumentNumbers.Scale(regrow, kind, factor);
            }
        }

        JsonNode? trees = root["trees"];
        DocumentNumbers.Scale(trees?["stump"], "seconds", factor);
        DocumentNumbers.Scale(trees?["sapling"], "seconds", factor);
        DocumentNumbers.Scale(trees?["young"], "seconds", factor);
    }
}
