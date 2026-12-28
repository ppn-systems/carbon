// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>How fast the stomach empties (<c>needs.json</c> <c>foodDecayPerMinute</c>).</summary>
internal sealed class HungerRule(double factor) : IDocumentRule
{
    public string Document => "needs";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents) =>
        DocumentNumbers.Scale(root, "foodDecayPerMinute", factor);
}
