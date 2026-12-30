// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Carbon.Application.World.Core;
using Carbon.Application.World.Quests;
using Carbon.Application.World;
using Carbon.Combat.Statuses.Config;
using Carbon.Infrastructure.Config;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Pets;
using Carbon.Creatures.Spawning.Config;
using Carbon.Data.Registry;
using Carbon.Economy;
using Carbon.Economy.Tower;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Progression.Races;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Weather;
using Carbon.Maps.Farming;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Skills;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;
using Carbon.Progression.Config;

namespace Carbon.Host.Configuration;

/// <summary>
/// The server domains built from one config snapshot (ADR-014). Boot and every hot reload build them the same way,
/// so the server always runs exactly the documents it serves.
/// </summary>
/// <param name="Economy">Items, recipes, loot and tunables.</param>
/// <param name="Needs">Survival needs tuning.</param>
/// <param name="Food">Edible items.</param>
/// <param name="Progression">Character progression tuning (ADR-021).</param>
/// <param name="StatusEffects">Status effect definitions and monster procs (ADR-029).</param>
/// <param name="Stamina">Stamina tuning (ADR-033).</param>
/// <param name="Water">Water movement and oxygen rules (ADR-032).</param>
/// <param name="Props">Natural prop regrowth rules (ADR-040).</param>
/// <param name="Races">Playable races, bodies and appearance options (ADR-042).</param>
/// <param name="Harvest">What each breakable prop drops (<c>props.json</c> <c>harvest</c>).</param>
/// <param name="Skills">Skill definitions and upgrade ranks (<c>skills.json</c>).</param>
/// <param name="Npcs">Friendly NPC definitions (<c>npcs.json</c>).</param>
/// <param name="Creatures">Monster definitions and spawn rules (<c>monsters.json</c> and <c>spawning.json</c>).</param>
/// <param name="Weather">Weather shares and effects (<c>weather.json</c>, ADR-091).</param>
/// <param name="Farming">Crop rules (<c>farming.json</c>, ADR-103).</param>
/// <param name="FarmingOdds">Harvest odds (<c>farming_odds.json</c>).</param>
/// <param name="Outposts">Who holds the outposts (<c>outposts.json</c>, ADR-205).</param>
/// <param name="Quests">The quest chain (<c>quests.json</c>, ADR-107).</param>
internal sealed record ServerGameConfig(
    GameEconomy Economy,
    NeedsConfig Needs,
    FoodCatalog Food,
    ProgressionConfig Progression,
    StatusEffectCatalog StatusEffects,
    StaminaConfig Stamina,
    WaterRules Water,
    PropRegrowthRules Props,
    RaceCatalog Races,
    PropHarvestTable Harvest,
    DefinitionRegistry<ushort, SkillDefinition> Skills,
    NpcCatalog Npcs,
    CreatureContent Creatures,
    WeatherRules Weather,
    FarmingRules Farming,
    FarmingOddsDocument FarmingOdds,
    OutpostDocument Outposts,
    QuestCatalog Quests)
{
    /// <summary>
    /// Documents a running server cannot swap yet, because what reads them is built once at boot. A reload that changes
    /// them is rejected, so clients never get data the server is not running. Restart the server to apply them.
    /// </summary>
    public static readonly FrozenSet<string> RestartRequiredDocuments =
        FrozenSet.ToFrozenSet(["structures", "monsters", "spawning", "npcs", "weather", "farming", "farming_odds", "outposts", "pets", "quests", "worlds", "achievements", "chat"], StringComparer.Ordinal);

    /// <summary>
    /// Documents the server and the client read from the copy built into them, so a restart does not apply an edit: it
    /// needs a new build. A reload that changes them is rejected.
    /// </summary>
    public static readonly FrozenSet<string> RebuildRequiredDocuments =
        FrozenSet.ToFrozenSet(["village_buildings", "mines"], StringComparer.Ordinal);

    /// <summary>Builds and validates every swappable server domain from <paramref name="catalog"/>.</summary>
    /// <param name="catalog">Config snapshot.</param>
    /// <returns>The validated domains.</returns>
    /// <exception cref="InvalidDataException">Thrown when a document is missing, malformed or inconsistent.</exception>
    public static ServerGameConfig Load(ConfigCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        try
        {
            GameEconomy economy = GameEconomy.Load(catalog);
            if (economy.LuckyWheelOdds is null || !economy.LuckyWheelOdds.IsConfigured)
            {
                throw RefusedConfigFile.Because("lucky_wheel_odds.json", "lucky_wheel_odds.json must be present and valid on the server (ADR-082).");
            }

            if (economy.Fishing is null)
            {
                throw RefusedConfigFile.Because("fishing.json", "fishing.json must be present and valid on the server (ADR-083).");
            }

            if (economy.Treasure is null)
            {
                throw RefusedConfigFile.Because("treasure.json", "treasure.json must be present and valid on the server (ADR-088).");
            }

            if (economy.VillageChests is null)
            {
                throw RefusedConfigFile.Because("village_chests.json", "village_chests.json must be present and valid on the server (ADR-072).");
            }

            NeedsConfig needs = Read(catalog, "needs.json", NeedsConfig.LoadFromJson);
            FoodCatalog food = Read(catalog, "food.json", json => FoodCatalog.LoadFromJson(json, needs.FoodMax));
            ProgressionConfig progression = Read(catalog, "progression.json", ProgressionConfig.LoadFromJson);
            StatusEffectCatalog statusEffects = Read(catalog, "status_effects.json", StatusEffectLoader.FromJson);
            CreatureContent creatures = LoadCreatures(catalog);
            MonsterCatalog monsters = creatures.Catalog;
            if (economy.Tower is null)
            {
                throw RefusedConfigFile.Because("tower.json", "tower.json must be present and valid on the server (ADR-095).");
            }

            RequireKnownTowerMonsters(economy.Tower, monsters);
            if (economy.WorldBoss is null)
            {
                throw RefusedConfigFile.Because("world_boss.json", "world_boss.json must be present and valid on the server (ADR-102).");
            }

            RequireKnownWorldBosses(economy.WorldBoss, monsters);
            RequireKnownProcMonsters(statusEffects, monsters);
            RequireKnownEnchantFamilies(economy.ItemRules.Enchantments, monsters);
            if (!statusEffects.TryGetByKey("bleeding", out _))
            {
                throw RefusedConfigFile.Because("status_effects.json", "status_effects.json must define 'bleeding' (the bleed rune enchant applies it, ADR-052).");
            }
            StaminaConfig stamina = Read(catalog, "stamina.json", StaminaConfig.LoadFromJson);
            RequireKnownItemCodes(stamina, economy);
            WaterRules water = Read(catalog, WaterRules.DocumentName + ".json", WaterRules.LoadFromJson);
            if (!statusEffects.TryGetByKey(water.DrowningEffect, out _))
            {
                throw RefusedConfigFile.Because("water.json", $"water.json drowningEffect '{water.DrowningEffect}' is not in status_effects.json.");
            }

            PropRegrowthRules props = Read(catalog, PropRegrowthRules.DocumentName + ".json", PropRegrowthRules.LoadFromJson);
            PropHarvestTable harvest = Read(catalog, PropRegrowthRules.DocumentName + ".json", PropHarvestTable.LoadFromJson);
            RequireKnownHarvestItems(harvest, economy);
            RaceCatalog races = Read(catalog, RaceCatalog.DocumentName + ".json", RaceCompiler.LoadFromJson);
            DefinitionRegistry<ushort, SkillDefinition> skills = catalog.TryGet(SkillBookCatalog.DocumentName, out ConfigCatalogEntry? skillsEntry)
                ? ConfigDocuments.Read(SkillBookCatalog.DocumentName + ".json", () => SkillBookCatalog.LoadFromJson(Encoding.UTF8.GetString(skillsEntry.Utf8.Span)))
                : SkillBookCatalog.LoadEmbedded();
            NpcCatalog npcs = catalog.TryGet(NpcCatalog.DocumentName, out ConfigCatalogEntry? npcsEntry)
                ? ConfigDocuments.Read(NpcCatalog.DocumentName + ".json", () => NpcCatalog.LoadFromJson(Encoding.UTF8.GetString(npcsEntry.Utf8.Span)))
                : NpcCatalog.LoadEmbedded();
            QuestCatalog quests = catalog.TryGet(QuestCatalog.DocumentName, out ConfigCatalogEntry? questsEntry)
                ? ConfigDocuments.Read(QuestCatalog.DocumentName + ".json", () => QuestCatalog.LoadFromJson(Encoding.UTF8.GetString(questsEntry.Utf8.Span)))
                : QuestCatalog.LoadEmbedded();
            _ = ConfigDocuments.Read(QuestCatalog.DocumentName + ".json", () => QuestRules.Compile(quests, monsters, economy.ItemRules.ItemCatalog, npcs));
            WeatherRules weather = Read(catalog, WeatherRules.DocumentName + ".json", WeatherRules.LoadFromJson);
            FarmingRules farming = Read(catalog, FarmingRules.DocumentName + ".json", FarmingRules.LoadFromJson);
            FarmingOddsDocument farmingOdds = Read(catalog, "farming_odds.json", FarmingRules.LoadOdds);
            OutpostDocument outposts = Read(catalog, OutpostRules.DocumentName + ".json", OutpostRules.Load);
            RequireKnownOutpostMonsters(outposts, monsters);
            return new ServerGameConfig(
                economy, needs, food, progression, statusEffects, stamina, water, props, races, harvest, skills, npcs, creatures, weather,
                farming, farmingOdds, outposts, quests);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or ArgumentException or FormatException)
        {
            throw new InvalidDataException($"Server config is invalid: {ex.Message}", ex);
        }
    }

    private static void RequireKnownOutpostMonsters(OutpostDocument outposts, MonsterCatalog monsters)
    {
        foreach (OutpostKind kind in Enum.GetValues<OutpostKind>())
        {
            OutpostKindDocument holders = outposts.Of(kind);
            foreach (string species in (string[])[holders.Leader, .. holders.Guards])
            {
                if (!monsters.TryGetIndex(species, out _))
                {
                    throw RefusedConfigFile.Because("outposts.json", $"outposts.json names the unknown monster '{species}'.");
                }
            }
        }
    }

    /// <summary>Builds the building catalog from <c>structures.json</c> in <paramref name="catalog"/>.</summary>
    /// <param name="catalog">Config snapshot.</param>
    /// <returns>The structure catalog.</returns>
    public static StructureCatalog LoadStructures(ConfigCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return Read(catalog, "structures.json", static json =>
        {
            StructureCatalog structures = StructureCatalog.Parse(json);
            VillageMaterializer.RequireKinds(structures, VillageBuildingCatalog.LoadEmbedded(structures));
            CavePortalMaterializer.RequireKinds(structures);
            return structures;
        });
    }

    /// <summary>Builds the monster catalog and spawning rules from <c>monsters.json</c> and <c>spawning.json</c>.</summary>
    /// <param name="catalog">Config snapshot.</param>
    /// <returns>The creature content.</returns>
    public static CreatureContent LoadCreatures(ConfigCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        CreatureContent creatures = new(
            Read(catalog, CreatureContent.MonstersFileName, MonsterCompiler.LoadFromJson),
            Read(catalog, CreatureContent.SpawningFileName, SpawningCompiler.LoadFromJson));
        return creatures with { Pets = Read(catalog, PetRules.FileName, json => PetRules.LoadFromJson(json, creatures.Catalog)) };
    }

    /// <summary>
    /// Registers the reload step that rebuilds the domains from each new snapshot and swaps them into
    /// <paramref name="world"/> together with the served manifest (or rejects the reload, changing nothing).
    /// </summary>
    internal static void BindHotReload(GameConfigStore config, AuthoritativeWorld world)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(world);
        BindHotReloadCore(config, () => world.Races, world.ApplyGameData);
    }

    /// <summary>Registers the hot-reload step across all worlds in <paramref name="worldDirectory"/>.</summary>
    public static void BindHotReload(GameConfigStore config, WorldDirectory worldDirectory)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(worldDirectory);
        BindHotReloadCore(config, () => worldDirectory.DefaultWorld.Races, worldDirectory.ApplyGameData);
    }

    private static void BindHotReloadCore(
        GameConfigStore config,
        Func<RaceCatalog> currentRaces,
        Action<WorldCatalogSnapshot> applySnapshot)
    {
        config.AddReloadStep((result, next) =>
        {
            foreach (string name in (IEnumerable<string>)[.. result.Changed, .. result.Removed])
            {
                if (RestartRequiredDocuments.Contains(name))
                {
                    throw RefusedConfigFile.Because($"{name}.json", $"'{name}.json' changed, and the running server cannot swap it; restart the server to apply it.");
                }

                if (RebuildRequiredDocuments.Contains(name))
                {
                    throw RefusedConfigFile.Because($"{name}.json", $"'{name}.json' changed, and the game reads the copy built into it; an edit needs a new build.");
                }
            }

            ServerGameConfig data = Load(next);
            RaceCompatibility.Require(data.Races, currentRaces());
            WorldCatalogSnapshot snapshot = new(
                data.Economy,
                data.Needs,
                data.Food,
                data.Progression,
                data.StatusEffects,
                data.Stamina,
                data.Water,
                data.Props,
                data.Races,
                data.Harvest,
                data.Skills);
            return () => applySnapshot(snapshot);
        });
    }

    /// <summary>Rejects a <c>tower.json</c> wave that names a monster missing from <c>monsters.json</c>.</summary>
    internal static void RequireKnownTowerMonsters(TowerTable tower, MonsterCatalog monsters)
    {
        foreach (TowerBand band in tower.Bands)
        {
            foreach (string monster in (IEnumerable<string>)[.. band.Monsters, band.Boss])
            {
                if (!monsters.TryGetIndex(monster, out _))
                {
                    throw RefusedConfigFile.Because("tower.json", $"tower.json names unknown monster '{monster}'.");
                }
            }
        }
    }

    /// <summary>Rejects a <c>world_boss.json</c> species that is no boss of <c>monsters.json</c>.</summary>
    internal static void RequireKnownWorldBosses(Carbon.Economy.WorldBoss.WorldBossTable table, MonsterCatalog monsters)
    {
        foreach (Carbon.Economy.WorldBoss.WorldBossSpecies species in table.Settings.Species)
        {
            if (!monsters.TryGetIndex(species.Monster, out ushort index) || !monsters.GetDefinition(index).IsBoss)
            {
                throw RefusedConfigFile.Because("world_boss.json", $"world_boss.json names '{species.Monster}', which is not a boss.");
            }
        }
    }

    /// <summary>Rejects a monster proc that names a monster missing from <c>monsters.json</c> (ADR-029 D1).</summary>
    /// <param name="statusEffects">Status effect catalog.</param>
    /// <param name="monsters">Monster catalog.</param>
    /// <exception cref="InvalidDataException">Thrown when a proc names an unknown monster.</exception>
    internal static void RequireKnownProcMonsters(StatusEffectCatalog statusEffects, MonsterCatalog monsters)
    {
        ArgumentNullException.ThrowIfNull(statusEffects);
        ArgumentNullException.ThrowIfNull(monsters);
        foreach (MonsterProcEntry proc in statusEffects.MonsterProcs)
        {
            if (!monsters.TryGetIndex(proc.Monster, out _))
            {
                throw RefusedConfigFile.Because("status_effects.json", $"status_effects.json monster proc names unknown monster '{proc.Monster}'.");
            }
        }
    }

    /// <summary>Rejects an <c>enchantments.json</c> family that names a monster <c>monsters.json</c> does not define (ADR-052).</summary>
    internal static void RequireKnownEnchantFamilies(EnchantmentCatalog enchantments, MonsterCatalog monsters)
    {
        ArgumentNullException.ThrowIfNull(enchantments);
        ArgumentNullException.ThrowIfNull(monsters);
        foreach (string family in (string[])["beast", "undead", "elemental"])
        {
            foreach (string monster in enchantments.GetFamilyMonsters(family))
            {
                if (!monsters.TryGetIndex(monster, out _))
                {
                    throw RefusedConfigFile.Because("enchantments.json", $"enchantments.json family '{family}' names unknown monster '{monster}'.");
                }
            }
        }
    }

    /// <summary>Rejects a <c>props.json</c> harvest entry whose drop or bonus names no <c>items.json</c> item.</summary>
    internal static void RequireKnownHarvestItems(PropHarvestTable harvest, GameEconomy economy)
    {
        ArgumentNullException.ThrowIfNull(harvest);
        ArgumentNullException.ThrowIfNull(economy);
        foreach (MapPropKind type in Enum.GetValues<MapPropKind>())
        {
            if (!harvest.TryGet(type, out PropHarvestRule rule))
            {
                continue;
            }

            foreach (string? code in (string?[])[rule.ItemCode, rule.BonusItemCode])
            {
                if (code is not null && !economy.ItemRules.ItemCatalog.TryGetByCode(code, out _))
                {
                    throw RefusedConfigFile.Because("props.json", $"props.json 'harvest' for '{type}' names unknown item '{code}'.");
                }
            }
        }
    }

    /// <summary>Rejects <c>itemSwingCosts</c> entries that name no item, so a typo cannot silently fall back to a default.</summary>
    private static void RequireKnownItemCodes(StaminaConfig stamina, GameEconomy economy)
    {
        HashSet<string> codes = new(StringComparer.Ordinal);
        foreach (ItemArchetype item in economy.ItemRules.Items.All)
        {
            _ = codes.Add(item.Code);
        }

        foreach (string code in stamina.ItemSwingCosts.Keys)
        {
            if (!codes.Contains(code))
            {
                throw RefusedConfigFile.Because("stamina.json", $"stamina.json 'itemSwingCosts' names unknown item '{code}'.");
            }
        }
    }

    private static T Read<T>(ConfigCatalog catalog, string fileName, Func<string, T> parse) =>
        ConfigDocuments.Read(fileName, () => parse(Read(catalog, fileName)));

    private static string Read(ConfigCatalog catalog, string fileName) =>
        Encoding.UTF8.GetString(catalog.GetUtf8(Path.GetFileNameWithoutExtension(fileName)));
}
