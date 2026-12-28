// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>
/// The SM and TN a quest promises and pays (<c>quests.json</c> <c>xp</c>). Its payment is not multiplied a second time.
/// </summary>
internal sealed class QuestPowerRule(int rate) : IDocumentRule
{
    public string Document => "quests";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents)
    {
        foreach (JsonNode? quest in root["quests"]?.AsArray() ?? [])
        {
            DocumentNumbers.ScaleWhole(quest, "xp", rate);
        }
    }
}
