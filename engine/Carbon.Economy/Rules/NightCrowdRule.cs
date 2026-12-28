// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>How many monsters the night brings (<c>spawning.json</c> <c>night.densityMultiplier</c>).</summary>
internal sealed class NightCrowdRule(double factor) : IDocumentRule
{
    public string Document => "spawning";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents) =>
        DocumentNumbers.Scale(root["night"], "densityMultiplier", factor);
}
