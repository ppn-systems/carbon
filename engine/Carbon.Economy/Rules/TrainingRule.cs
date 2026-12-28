// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>
/// How long a skill is trained (<c>progression.json</c> <c>skillTraining</c>). The longest duration shrinks with the ranks,
/// so a tier that is capped is trained as many times faster as the rest. The skip price follows the time left, so it
/// needs no change.
/// </summary>
internal sealed class TrainingRule(double factor) : IDocumentRule
{
    public string Document => "progression";

    public void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents)
    {
        JsonNode? training = root["skillTraining"];
        DocumentNumbers.ScaleWhole(training, "maxDurationSeconds", factor, floor: 1L);
        foreach (JsonNode? rank in training?["ranks"]?.AsArray() ?? [])
        {
            DocumentNumbers.ScaleWhole(rank, "durationSeconds", factor, floor: 1L);
        }
    }
}
