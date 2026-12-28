// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>Monsters' health and damage (<c>monsters.json</c> <c>toughness</c>), which every birth takes on.</summary>
internal sealed class MonsterToughnessRule(double health, double damage) : IDocumentRule
{
    public string Document => "monsters";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents) =>
        root["toughness"] = new JsonObject { ["health"] = JsonValue.Create(health), ["damage"] = JsonValue.Create(damage) };
}
