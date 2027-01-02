// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy;
using Carbon.Maps.Biomes;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Data.Registry;
using Carbon.Progression.Config;
using Carbon.Progression.Quests;
using Carbon.Progression.Skills;

namespace Carbon.BalanceSim;

/// <summary>
/// Every config document the simulator reads, loaded through the same loaders the server uses: the files become a
/// <see cref="ConfigCatalog"/> (as <c>GameConfigStore</c> builds it), then <see cref="GameEconomy.Load(ConfigCatalog)"/>,
/// <see cref="CreatureContent.FromJson"/> and <see cref="ProgressionConfig.LoadFromJson"/> compile and validate them.
/// </summary>
internal sealed class BalanceContent
{
    private BalanceContent(ConfigCatalog catalog, GameEconomy economy, CreatureContent creatures, ProgressionConfig progression, DefinitionRegistry<ushort, SkillDefinition> skills)
    {
        this.Skills = skills;
        this.Catalog = catalog;
        this.Economy = economy;
        this.Creatures = creatures;
        this.Progression = progression;
        this.Scaling = new MonsterScaling(creatures.Spawning);
        string props = Read(catalog, "props.json");
        this.Harvest = PropHarvestTable.LoadFromJson(props);
        this.Trees = PropRegrowthRules.LoadFromJson(props).Trees;
        this.Quests = QuestCatalog.LoadFromJson(Read(catalog, "quests.json"));
    }

    /// <summary>Gets the raw config catalog.</summary>
    public ConfigCatalog Catalog { get; }

    /// <summary>Gets items, recipes, loot, prices, forge, enchant and repair rules.</summary>
    public GameEconomy Economy { get; }

    /// <summary>Gets the monster catalog and spawning config.</summary>
    public CreatureContent Creatures { get; }

    /// <summary>Gets the XP curve, stat and mitigation rules.</summary>
    public ProgressionConfig Progression { get; }

    /// <summary>Gets the skill definitions, whose passive masteries scale damage.</summary>
    public DefinitionRegistry<ushort, SkillDefinition> Skills { get; }

    /// <summary>Gets what each harvestable prop gives.</summary>
    public PropHarvestTable Harvest { get; }

    /// <summary>Gets how trees grow and what a felled one gives.</summary>
    public TreeGrowthRules Trees { get; }

    /// <summary>Gets the quest chain.</summary>
    public QuestCatalog Quests { get; }

    /// <summary>Gets the monster level and stat scaling.</summary>
    public MonsterScaling Scaling { get; }

    /// <summary>Gets the habitats of the world above. The underworld is measured by a pass of its own.</summary>
    public IEnumerable<SpawnTable> SurfaceTables => this.Creatures.Spawning.SpawnTables.Where(t => !BiomeLand.IsDeep(t.Biome));

    /// <summary>Gets the text of a config document by its base name.</summary>
    public string Text(string name) => Encoding.UTF8.GetString(this.Catalog.GetUtf8(name));

    /// <summary>Loads every <c>*.json</c> document of <paramref name="configDirectory"/>.</summary>
    /// <param name="configDirectory">Usually <c>resources/config</c>.</param>
    /// <returns>The loaded content.</returns>
    public static BalanceContent LoadFromDirectory(string configDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configDirectory);
        List<ConfigCatalogEntry> entries = [];
        string[] files = Directory.GetFiles(configDirectory, "*.json");
        Array.Sort(files, StringComparer.Ordinal);
        foreach (string file in files)
        {
            byte[] utf8 = File.ReadAllBytes(file);
            entries.Add(new ConfigCatalogEntry(Path.GetFileNameWithoutExtension(file), ConfigContentHash.Compute(utf8), 1U, utf8));
        }

        ConfigCatalog catalog = new(1U, entries);
        GameEconomy economy = GameEconomy.Load(catalog);
        CreatureContent creatures = CreatureContent.FromJson(Read(catalog, MonsterCompiler.FileName), Read(catalog, SpawningCompiler.FileName));
        ProgressionConfig progression = ProgressionConfig.LoadFromJson(Read(catalog, "progression.json"));
        DefinitionRegistry<ushort, SkillDefinition> skills = SkillBookCatalog.LoadFromJson(Read(catalog, "skills.json"));
        return new BalanceContent(catalog, economy, creatures, progression, skills);
    }

    /// <summary>Finds <c>resources/config</c> by walking up from <paramref name="start"/>.</summary>
    /// <param name="start">Directory to start from.</param>
    /// <returns>The config directory.</returns>
    /// <exception cref="DirectoryNotFoundException">Thrown when no ancestor holds <c>resources/config</c>.</exception>
    public static string FindConfigDirectory(string start)
    {
        for (DirectoryInfo? dir = new(start); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "resources", "config");
            if (File.Exists(Path.Combine(candidate, "progression.json")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException($"No resources/config above '{start}'.");
    }

    private static string Read(ConfigCatalog catalog, string fileName) =>
        Encoding.UTF8.GetString(catalog.GetUtf8(Path.GetFileNameWithoutExtension(fileName)));
}
