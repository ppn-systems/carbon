// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Economy.Rules;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>What the rules of a world change in the shipped config documents, and what they leave alone (ADR-202 D2–D4).</summary>
public sealed class RuledDocumentsTests
{
    private static readonly WorldRules s_harsh = new() { Difficulty = Difficulty.Harsh };
    private static readonly WorldRules s_relaxed = new() { Difficulty = Difficulty.Relaxed };

    [Fact]
    public void Apply_StandardRules_LeavesEveryDocumentAsItIs()
    {
        Dictionary<string, byte[]> documents = Shipped();
        Dictionary<string, byte[]> before = new(documents);

        RuledDocuments.Apply(WorldRules.Standard, documents);

        documents.Should().HaveSameCount(before);
        documents.Should().OnlyContain(pair => ReferenceEquals(pair.Value, before[pair.Key]));
    }

    [Theory]
    [InlineData(Difficulty.Relaxed, "needs", "hungerRate", 0.5)]
    [InlineData(Difficulty.Harsh, "spawning", "night", 1.3)]
    public void Apply_Difficulty_ScalesTheNumberOfItsDocument(Difficulty difficulty, string document, string number, double factor)
    {
        Func<JsonNode, double> read = number == "night"
            ? static root => (double)root["night"]!["densityMultiplier"]!
            : static root => (double)root["foodDecayPerMinute"]!;
        Dictionary<string, byte[]> documents = Shipped();
        double before = read(Parse(documents, document));

        RuledDocuments.Apply(new WorldRules { Difficulty = difficulty }, documents);

        read(Parse(documents, document)).Should().BeApproximately(before * factor, 1e-9);
    }

    [Fact]
    public void Apply_Relaxed_TakesNoGoldAtDeath()
    {
        Dictionary<string, byte[]> documents = Shipped();

        RuledDocuments.Apply(s_relaxed, documents);

        JsonNode penalty = Parse(documents, "economy")["deathPenalty"]!;
        ((long)penalty["dropPercent"]!).Should().Be(0L);
        ((long)penalty["floorGoldPerLevel"]!).Should().Be(0L);
        ((long)penalty["capGoldPerLevel"]!).Should().Be(0L);
    }

    [Fact]
    public void Apply_Harsh_TakesHalfAsMuchGoldAgainAtDeath()
    {
        Dictionary<string, byte[]> documents = Shipped();
        JsonNode before = Parse(documents, "economy")["deathPenalty"]!;

        RuledDocuments.Apply(s_harsh, documents);

        JsonNode after = Parse(documents, "economy")["deathPenalty"]!;
        foreach (string key in new[] { "dropPercent", "floorGoldPerLevel", "capGoldPerLevel" })
        {
            ((long)after[key]!).Should().Be((long)Math.Round((long)before[key]! * 1.5, MidpointRounding.AwayFromZero), key);
        }
    }

    [Fact]
    public void Apply_Relaxed_FoodKeepsTwiceAsLong()
    {
        Dictionary<string, byte[]> documents = Shipped();
        List<double> before = Numbers(Parse(documents, "food").AsArray(), "spoilSeconds");

        RuledDocuments.Apply(s_relaxed, documents);

        Numbers(Parse(documents, "food").AsArray(), "spoilSeconds").Should().Equal(before.Select(seconds => Math.Min(seconds * 2d, 7d * 24d * 3600d)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Apply_GrowthRate_CropsTreesAndPropsComeSooner(int rate)
    {
        Dictionary<string, byte[]> documents = Shipped();
        List<double> crops = Numbers(Parse(documents, "farming")["crops"]!.AsArray(), "growMinutes");
        double bush = (double)Parse(documents, "props")["regrowSeconds"]!["bush"]!;
        double sapling = (double)Parse(documents, "props")["trees"]!["sapling"]!["seconds"]!;

        RuledDocuments.Apply(new WorldRules { GrowthRate = rate }, documents);

        Numbers(Parse(documents, "farming")["crops"]!.AsArray(), "growMinutes").Should()
            .Equal(crops.Select(minutes => Math.Max(1d, Math.Round(minutes / rate, MidpointRounding.AwayFromZero))));
        ((double)Parse(documents, "props")["regrowSeconds"]!["bush"]!).Should().Be(bush / rate);
        ((double)Parse(documents, "props")["trees"]!["sapling"]!["seconds"]!).Should().Be(sapling / rate);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void Apply_TrainingRate_EveryRankAndTheLongestTrainingShrink(int rate)
    {
        Dictionary<string, byte[]> documents = Shipped();
        JsonNode training = Parse(documents, "progression")["skillTraining"]!;
        List<double> ranks = Numbers(training["ranks"]!.AsArray(), "durationSeconds");

        RuledDocuments.Apply(new WorldRules { TrainingRate = rate }, documents);

        JsonNode after = Parse(documents, "progression")["skillTraining"]!;
        Numbers(after["ranks"]!.AsArray(), "durationSeconds").Should()
            .Equal(ranks.Select(seconds => Math.Max(1d, Math.Round(seconds / rate, MidpointRounding.AwayFromZero))));
        ((double)after["maxDurationSeconds"]!).Should().Be(Math.Round((double)training["maxDurationSeconds"]! / rate, MidpointRounding.AwayFromZero));
        ((double)after["singleplayerKillSeconds"]!).Should().Be((double)training["singleplayerKillSeconds"]!, "the rate shortens the training, not what a kill takes off it too");
    }

    [Fact]
    public void Apply_PowerRate_QuestsPromiseWhatTheyWillPay()
    {
        Dictionary<string, byte[]> documents = Shipped();
        List<double> before = Numbers(Parse(documents, "quests")["quests"]!.AsArray(), "xp");

        RuledDocuments.Apply(new WorldRules { PowerRate = 5 }, documents);

        before.Should().NotBeEmpty();
        Numbers(Parse(documents, "quests")["quests"]!.AsArray(), "xp").Should().Equal(before.Select(xp => xp * 5d));
    }

    [Fact]
    public void Apply_Harsh_MonstersAreTougher()
    {
        Dictionary<string, byte[]> documents = Shipped();

        RuledDocuments.Apply(s_harsh, documents);

        JsonNode toughness = Parse(documents, "monsters")["toughness"]!;
        ((double)toughness["health"]!).Should().Be(1.3);
        ((double)toughness["damage"]!).Should().Be(1.35);
    }

    [Fact]
    public void Apply_Harsh_RareDropsAreAQuarterLikelier()
    {
        Dictionary<string, byte[]> documents = Shipped();
        HashSet<string> rare = [.. Parse(documents, "items")["items"]!.AsArray()
            .Where(item => (string?)item!["rarity"] is "rare" or "epic" or "legendary")
            .Select(item => (string)item!["code"]!)];
        List<double> before = RareShares(Parse(documents, "loot"), rare);
        List<double> signatures = SignatureChances(Parse(documents, "loot"));

        RuledDocuments.Apply(s_harsh, documents);

        List<double> after = RareShares(Parse(documents, "loot"), rare);
        before.Should().Contain(share => share > 0d && share < 0.8);
        for (int i = 0; i < before.Count; i++)
        {
            // A table with nothing else to take the share from stays as it was.
            double expected = before[i] > 0d && before[i] * 1.25 < 1d ? before[i] * 1.25 : before[i];
            after[i].Should().BeApproximately(expected, 1e-12);
        }

        SignatureChances(Parse(documents, "loot")).Should().Equal(signatures.Select(ppm => Math.Round(ppm * 1.25, MidpointRounding.AwayFromZero)));
    }

    private static Dictionary<string, byte[]> Shipped() =>
        Directory.GetFiles(RepositoryPaths.ConfigDirectory, "*.json")
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path), File.ReadAllBytes, StringComparer.Ordinal);

    private static JsonNode Parse(Dictionary<string, byte[]> documents, string name) => JsonNode.Parse(documents[name])!;

    private static List<double> Numbers(JsonArray owners, string key) =>
        [.. owners.Where(owner => owner![key] is not null).Select(owner => (double)owner![key]!)];

    private static List<double> RareShares(JsonNode loot, HashSet<string> rare) =>
    [
        .. loot["tables"]!.AsArray().Select(table =>
        {
            JsonArray entries = table!["entries"]?.AsArray() ?? [];
            double total = ((double?)table["nothingWeight"] ?? 0d) + entries.Sum(entry => (double)entry!["weight"]!);
            double wanted = entries.Where(entry => (string?)entry!["item"] is { } item && rare.Contains(item)).Sum(entry => (double)entry!["weight"]!);
            return total == 0d ? 0d : wanted / total;
        }),
    ];

    private static List<double> SignatureChances(JsonNode loot) =>
        [.. loot["tables"]!.AsArray().Where(table => table!["signature"] is not null).Select(table => (double)table!["signature"]!["chancePpm"]!)];
}
