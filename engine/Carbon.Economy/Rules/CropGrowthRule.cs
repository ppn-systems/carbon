// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>How long a crop grows (<c>farming.json</c> <c>growMinutes</c>), a whole number of minutes.</summary>
internal sealed class CropGrowthRule(double factor) : IDocumentRule
{
    public string Document => "farming";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents)
    {
        foreach (JsonNode? crop in root["crops"]?.AsArray() ?? [])
        {
            DocumentNumbers.ScaleWhole(crop, "growMinutes", factor, floor: 1L);
        }
    }
}
