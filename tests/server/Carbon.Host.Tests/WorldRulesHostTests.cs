// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Contracts.Maps.Farming;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Seasons;
using Carbon.Host.Composition;
using Carbon.Host.Configuration;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The rules of a world from the variables the launcher sets to the documents that are served, the tables the server runs on
/// and the festival held from the start (ADR-202 D2, D5).
/// </summary>
public sealed class WorldRulesHostTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("carbon-world-rules").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Load_StandardRules_ServesTheDocumentsAsTheyAre()
    {
        HostContent content = ContentStep.Load(this.Launch(), NullLogger.Instance);
        GameConfigStore untouched = GameConfigStore.Load(content.Config.Directory, ContentStep.ServerOnlyDocuments);

        content.Config.Entries.Select(entry => (entry.Name, entry.ContentHash)).Should()
            .Equal(untouched.Entries.Select(entry => (entry.Name, entry.ContentHash)));
    }

    [Fact]
    public void Load_FasterRates_ServesAndRunsOnTheSameTimes()
    {
        HostContent standard = ContentStep.Load(this.Launch(), NullLogger.Instance);
        HostContent ruled = ContentStep.Load(
            this.Launch(("DIFFICULTY", "relaxed"), ("GROWTH_RATE", "4"), ("TRAINING_RATE", "5")), NullLogger.Instance);

        AssertTimes(standard, ruled);

        ruled.Config.Reload().Refusal.Should().BeNull();

        AssertTimes(standard, ruled);
    }

    [Theory]
    [InlineData("halloween", SeasonKind.Halloween)]
    [InlineData("none", SeasonKind.None)]
    [InlineData("calendar", null)]
    public async Task Create_TheWorlds_HoldTheFestivalOfTheirRules(string word, SeasonKind? held)
    {
        ServerLaunch launch = this.Launch(("FESTIVAL", word));
        HostContent content = ContentStep.Load(launch, NullLogger.Instance);
        using HostStores stores = await StoreStep.OpenAsync(launch).ConfigureAwait(true);
        HostSettings settings = new(launch, OperationsOptions.FromEnvironment(static _ => null));

        HostWorlds worlds = WorldStep.Create(
            settings, content, stores, await EntropyStep.LoadAsync(stores, launch).ConfigureAwait(true),
            WireStep.Create(NullLoggerFactory.Instance), NullLogger.Instance);

        worlds.Shared.SeasonSwitch.Forced.Should().Be(held);
    }

    [Fact]
    public void Read_AWordThatIsNotARule_RefusesTheStart()
    {
        Action act = () => this.Launch(("DIFFICULTY", "nightmare"));

        act.Should().Throw<RefusedSettingException>().WithMessage("*CARBON_SINGLEPLAYER_DIFFICULTY*nightmare*");
    }

    private static void AssertTimes(HostContent standard, HostContent ruled)
    {
        // Training: the table the server runs on, and the document a client reads.
        int[] usual = [.. standard.Game.Progression.SkillTraining.Ranks.Select(rank => rank.DurationSeconds)];
        int[] run = [.. ruled.Game.Progression.SkillTraining.Ranks.Select(rank => rank.DurationSeconds)];
        run.Should().Equal(usual.Select(seconds => (int)Math.Round(seconds / 5d, MidpointRounding.AwayFromZero)));
        Served(ruled, "progression")["skillTraining"]!["ranks"]!.AsArray().Select(rank => (int)rank!["durationSeconds"]!).Should().Equal(run);

        // Crops.
        int[] grown = [.. Served(ruled, "farming")["crops"]!.AsArray().Select(crop => (int)crop!["growMinutes"]! * 60)];
        List<int> runCrops = [.. Enum.GetValues<CropKind>().Select(ruled.Game.Farming.GrowSeconds).Where(s => s > 0)];
        runCrops.Should().BeEquivalentTo(grown);
        runCrops.Sum().Should().BeLessThan(Enum.GetValues<CropKind>().Sum(standard.Game.Farming.GrowSeconds));

        // Freshness.
        standard.Game.Food.TryGetIndex("berries", out int index).Should().BeTrue();
        float kept = ruled.Game.Food.Get(index).SpoilSeconds;
        kept.Should().Be(standard.Game.Food.Get(index).SpoilSeconds * 2f);
        JsonNode berries = Served(ruled, "food").AsArray().Single(food => (string)food!["itemId"]! == "berries")!;
        ((float)berries["spoilSeconds"]!).Should().Be(kept);
    }

    private static JsonNode Served(HostContent content, string document)
    {
        content.Config.Catalog.TryGet(document, out Carbon.Configuration.Catalog.ConfigCatalogEntry? entry).Should().BeTrue();
        return JsonNode.Parse(entry!.Utf8.Span)!;
    }

    private ServerLaunch Launch(params (string Rule, string Word)[] rules)
    {
        Dictionary<string, string> env = rules.ToDictionary(rule => "CARBON_SINGLEPLAYER_" + rule.Rule, rule => rule.Word);
        env["CARBON_DB_PROVIDER"] = "sqlite";
        env["CARBON_DB_CONNECTION"] = $"Data Source={Path.Combine(_root, "world.db")}";
        return LaunchReader.Read(new HostRuntimeOptions(), env.GetValueOrDefault, ["--singleplayer"]);
    }
}
