// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>
/// Changes the config documents by the rules of a world, before they are compiled and before they are sent, so that server
/// and client read the same number (ADR-202 D2). <see cref="WorldRules.Standard"/> touches nothing.
/// </summary>
public static class RuledDocuments
{
    /// <summary>Rewrites the documents the rules change; every other one keeps its bytes.</summary>
    /// <param name="rules">The rules of the world.</param>
    /// <param name="documents">The documents by name.</param>
    /// <exception cref="InvalidDataException">A document a rule changes is not the JSON it should be.</exception>
    public static void Apply(WorldRules rules, IDictionary<string, byte[]> documents)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(documents);
        IReadOnlyDictionary<string, byte[]> read = new ReadOnlyDictionary<string, byte[]>(documents);
        foreach (IDocumentRule rule in RulesOf(rules))
        {
            if (!documents.TryGetValue(rule.Document, out byte[]? bytes))
            {
                continue;
            }

            try
            {
                JsonNode root = JsonNode.Parse(bytes) ?? throw new JsonException("The document is empty.");
                rule.Apply(root, read);
                documents[rule.Document] = Write(root);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                throw new InvalidDataException($"{rule.Document}.json: the rules of the world cannot read it. {ex.Message}", ex);
            }
        }
    }

    private static List<IDocumentRule> RulesOf(WorldRules rules)
    {
        DifficultyNumbers numbers = DifficultyNumbers.Of(rules.Difficulty);
        List<IDocumentRule> found = [];
        Add(numbers.DeathGoldLost, static f => new DeathGoldRule(f));
        Add(numbers.HungerRate, static f => new HungerRule(f));
        Add(numbers.FoodKeeping, static f => new FoodKeepingRule(f));
        Add(numbers.NightCrowd, static f => new NightCrowdRule(f));
        Add(numbers.RareDrop, static f => new RareDropRule(f));
        if (numbers.MonsterHealth != 1d || numbers.MonsterDamage != 1d)
        {
            found.Add(new MonsterToughnessRule(numbers.MonsterHealth, numbers.MonsterDamage));
        }

        Add(1d / rules.GrowthRate, static f => new CropGrowthRule(f));
        Add(1d / rules.GrowthRate, static f => new PropGrowthRule(f));
        Add(1d / rules.TrainingRate, static f => new TrainingRule(f));
        if (rules.PowerRate != 1)
        {
            found.Add(new QuestPowerRule(rules.PowerRate));
        }

        return found;

        void Add(double factor, Func<double, IDocumentRule> rule)
        {
            if (factor != 1d)
            {
                found.Add(rule(factor));
            }
        }
    }

    private static byte[] Write(JsonNode root)
    {
        ArrayBufferWriter<byte> buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            root.WriteTo(writer);
        }

        return buffer.WrittenSpan.ToArray();
    }
}
