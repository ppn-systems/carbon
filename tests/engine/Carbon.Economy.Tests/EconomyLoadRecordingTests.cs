// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// How the economy takes a missing and a malformed copy of each of its documents, from a config snapshot and from a folder.
/// </summary>
public sealed class EconomyLoadRecordingTests : IDisposable
{
    private static readonly string[] s_documents =
    [
        "items", "recipes", "economy", "crafting_fees", "loot", "enhancement", "repair", "traders", "enchantments", "lucky_wheel",
        "lucky_wheel_odds", "fishing", "treasure", "village_chests", "item_sets", "tower", "gems", "world_boss", "seasons", "festival", "rift", "item_bags",
    ];

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("carbon-economy-load-");

    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void Load_EachDocumentMissingOrMalformed_AnswersAsRecorded()
    {
        List<string> actual = [];
        foreach (string document in s_documents)
        {
            actual.Add($"snapshot, {document} missing => {this.Outcome(() => GameEconomy.Load(Snapshot(document, replacement: null)))}");
            actual.Add($"folder, {document} missing => {this.Outcome(() => GameEconomy.LoadFromDirectory(this.Folder(document, replacement: null)))}");
            actual.Add($"snapshot, {document} malformed => {this.Outcome(() => GameEconomy.Load(Snapshot(document, "{")))}");
            actual.Add($"folder, {document} malformed => {this.Outcome(() => GameEconomy.LoadFromDirectory(this.Folder(document, "{")))}");
        }

        string recording = Path.Combine(RepositoryPaths.Root, "tests", "engine", "Carbon.Economy.Tests", "Recordings", "load.txt");
        actual.Should().Equal(File.ReadAllLines(recording));
    }

    private static string Shipped(string document) => File.ReadAllText(RepositoryPaths.ConfigFile(document + ".json"));

    private static ConfigCatalog Snapshot(string document, string? replacement)
    {
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in s_documents)
        {
            string? text = name == document ? replacement : Shipped(name);
            if (text is not null)
            {
                byte[] utf8 = Encoding.UTF8.GetBytes(text);
                entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1, utf8));
            }
        }

        return new ConfigCatalog(1, entries);
    }

    private string Folder(string document, string? replacement)
    {
        foreach (string name in s_documents)
        {
            string path = Path.Combine(_directory.FullName, name + ".json");
            string? text = name == document ? replacement : Shipped(name);
            if (text is null)
            {
                File.Delete(path);
            }
            else
            {
                File.WriteAllText(path, text);
            }
        }

        return _directory.FullName;
    }

    // What was loaded is told by the optional parts that are not there; a refusal by its type and whole message.
    private string Outcome(Func<GameEconomy> load)
    {
        try
        {
            GameEconomy economy = load();
            object?[] optional =
            [
                economy.Traders, economy.LuckyWheelOdds, economy.Fishing, economy.Treasure, economy.VillageChests, economy.Tower, economy.WorldBoss,
                economy.Seasons, economy.Festivals, economy.Rift,
            ];
            string[] names = ["traders", "odds", "fishing", "treasure", "village chests", "tower", "world boss", "seasons", "festivals", "rift"];
            string absent = string.Join(", ", names.Where((_, i) => optional[i] is null));
            return absent.Length == 0 ? "loaded" : $"loaded without {absent}";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return $"{ex.GetType().Name}: {ex.Message.Replace(_directory.FullName, "<dir>", StringComparison.Ordinal).ReplaceLineEndings("\\n")}";
        }
    }
}
