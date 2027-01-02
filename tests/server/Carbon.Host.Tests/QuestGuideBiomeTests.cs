// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Application.World.Quests;
using Carbon.Creatures;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy;
using Carbon.Maps.Biomes;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// A quest's <c>guide</c> is written by hand and sent to the client, while <c>spawning.json</c> stays on the server:
/// each listed biome must really hold the goal (ADR-122 D3).
/// </summary>
public sealed class QuestGuideBiomeTests
{
    private static readonly CreatureContent s_creatures = CreatureContent.LoadDefault();

    [Fact]
    public void EveryGuideBiome_SpawnsTheMonsterOrHasItsLair()
    {
        List<QuestDefinition> guided = [.. Enumerable.Range(0, QuestCatalog.Embedded.Count)
            .Select(static i => QuestCatalog.Embedded[i])
            .Where(static quest => quest.Guide.Count > 0)];

        guided.Should().NotBeEmpty();
        foreach (QuestDefinition quest in guided)
        {
            quest.Kind.Should().BeOneOf(QuestGoalKind.Kill, QuestGoalKind.Boss);
            foreach (string name in quest.Guide)
            {
                BiomeKind biome = Enum.Parse<BiomeKind>(name);
                Holds(s_creatures.Spawning, biome, quest).Should().BeTrue($"quest '{quest.Id}' sends the player to {biome}");
            }
        }
    }

    [Fact]
    public void Compile_WhenAGuideNamesNoBiome_Fails()
    {
        QuestCatalog chain = QuestCatalog.LoadFromJson(
            """{"quests":[{"id":"lost","kind":"Kill","target":"wild_slime","count":1,"chapter":1,"speaker":"elder","recommendedLevel":1,"guide":["Moon"]}]}""");

        Action compile = () => QuestRules.Compile(
            chain, s_creatures.Catalog, GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!).ItemRules.ItemCatalog, NpcCatalog.Embedded);

        compile.Should().Throw<InvalidDataException>().WithMessage("*Moon*");
    }

    private static bool Holds(SpawningConfig spawning, BiomeKind biome, QuestDefinition quest)
    {
        IEnumerable<BossLairConfig> lairs = spawning.LandBossLairs;
        if (spawning.CavernBossLairs is { } cavern)
        {
            lairs = lairs.Append(cavern);
        }

        bool lair = lairs.Any(l => l.Biomes.Contains(biome.ToString()) && (quest.Target.Length == 0 || l.Monster == quest.Target));
        bool table = quest.Kind == QuestGoalKind.Kill &&
            spawning.SpawnTables.Any(t => t.Biome == biome && t.Entries.Any(e => e.Monster == quest.Target && e.Weight > 0));
        return lair || table;
    }
}
