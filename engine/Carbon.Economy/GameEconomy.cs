// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Carbon.Configuration.Catalog;
using Carbon.Economy.Config;
using Carbon.Economy.Config.Modeling;
using Carbon.Economy.Crafting;
using Carbon.Economy.Fishing;
using Carbon.Economy.Loot;
using Carbon.Economy.LuckyWheel;
using Carbon.Economy.Rift;
using Carbon.Economy.Tower;
using Carbon.Economy.Treasure;
using Carbon.Economy.WorldBoss;
using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.LuckyWheel;
using Carbon.Items.Repair;
using Carbon.Items.Sets;
using Carbon.Items.Sockets;
using Carbon.Economy.Seasons;

namespace Carbon.Economy;

/// <summary>
/// The validated economy data set the server loads at boot from <c>resources/config</c>:
/// items, recipes, tunables and loot tables plus the services built on them.
/// </summary>
public sealed class GameEconomy
{
    /// <summary>File name of the item catalog.</summary>
    public const string ItemsFile = "items.json";

    /// <summary>File name of the recipe catalog.</summary>
    public const string RecipesFile = "recipes.json";

    /// <summary>File name of the economy tunables.</summary>
    public const string EconomyFile = "economy.json";

    /// <summary>File name of the station fees, synced to clients (ADR-115).</summary>
    public const string CraftingFeesFile = CraftingFeeConfig.FileName;

    /// <summary>File name of the loot tables.</summary>
    public const string LootFile = "loot.json";

    /// <summary>File name of the forge enhancement table (ADR-024).</summary>
    public const string EnhancementFile = "enhancement.json";

    /// <summary>File name of the repair rules (ADR-028).</summary>
    public const string RepairFile = "repair.json";

    /// <summary>File name of the enchant pool (ADR-052; the shipped copy is used when a config set has none).</summary>
    public const string EnchantmentsFile = "enchantments.json";

    /// <summary>File name of the armor sets (ADR-087).</summary>
    public const string ItemSetsFile = "item_sets.json";

    /// <summary>File name of the socket and gem rules (ADR-093).</summary>
    public const string GemsFile = "gems.json";

    /// <summary>File name of the Lucky Wheel prize layout (ADR-082; the shipped copy is used when a config set has none).</summary>
    public const string LuckyWheelFile = "lucky_wheel.json";

    /// <summary>File name of the server-only Lucky Wheel roll weights (optional, ADR-082).</summary>
    public const string LuckyWheelOddsFile = LuckyWheelOddsTable.FileName;

    /// <summary>Server-only fishing table file name.</summary>
    public const string FishingFile = FishingTable.FileName;

    /// <summary>Server-only treasure table file name.</summary>
    public const string TreasureFile = TreasureTable.FileName;

    /// <summary>File name of the trader profiles (optional, ADR-025).</summary>
    public const string TradersFile = TraderCatalog.FileName;

    private GameEconomy(
        ItemCatalog items,
        RecipeCatalog recipes,
        EconomyConfig config,
        CraftingFeeConfig craftingFees,
        LootCatalog loot,
        EnhancementTable enhancement,
        RepairTable repair,
        TraderCatalog? traders,
        EnchantmentCatalog enchantments,
        LuckyWheelTable luckyWheel,
        LuckyWheelOddsTable? luckyWheelOdds,
        FishingTable? fishing,
        TreasureTable? treasure,
        ItemSetCatalog itemSets,
        TowerTable? tower,
        GemCatalog gems,
        WorldBossTable? worldBoss,
        SeasonCalendar? seasons,
        FestivalCatalog? festivals)
    {
        this.WorldBoss = worldBoss;
        this.Seasons = seasons;
        this.Festivals = festivals;
        this.Fishing = fishing;
        this.Treasure = treasure;
        this.Tower = tower;
        this.Traders = traders;
        this.LuckyWheelOdds = luckyWheelOdds;
        this.Items = items;
        this.Recipes = recipes;
        this.Config = config;
        this.Loot = loot;
        this.ItemRules = new ItemRules(items, recipes, enhancement, repair, enchantments, luckyWheel, itemSets, gems);
        this.Prices = new PriceBook(items, config, craftingFees, traders);
        this.Vendor = new VendorExchange(this.Prices);
        this.Checkout = new CraftingCheckout(this.Prices);
    }

    /// <summary>Gets the item catalog.</summary>
    public ItemCatalog Items { get; }

    /// <summary>Gets the recipe catalog.</summary>
    public RecipeCatalog Recipes { get; }

    /// <summary>Gets the item stat and recipe rules built from <see cref="Items"/> and <see cref="Recipes"/>.</summary>
    public ItemRules ItemRules { get; }

    /// <summary>Gets the economy tunables.</summary>
    public EconomyConfig Config { get; }

    /// <summary>Gets the loot tables.</summary>
    public LootCatalog Loot { get; }

    /// <summary>Gets the price rules.</summary>
    public PriceBook Prices { get; }

    /// <summary>Gets the trader profiles, or <see langword="null"/> when no <c>traders.json</c> was loaded.</summary>
    public TraderCatalog? Traders { get; }

    /// <summary>Gets the server-only Lucky Wheel roll weights, or <see langword="null"/> when no <c>lucky_wheel_odds.json</c> was loaded.</summary>
    public LuckyWheelOddsTable? LuckyWheelOdds { get; }

    /// <summary>Gets the server-only fishing table, or <see langword="null"/> when no <c>fishing.json</c> was loaded.</summary>
    public FishingTable? Fishing { get; }

    /// <summary>Gets the server-only treasure table, or <see langword="null"/> when no <c>treasure.json</c> was loaded.</summary>
    public TreasureTable? Treasure { get; }

    /// <summary>Gets the server-only challenge tower table, or <see langword="null"/> when no <c>tower.json</c> was loaded.</summary>
    public TowerTable? Tower { get; }

    /// <summary>Gets the server-only world boss table, or <see langword="null"/> when no <c>world_boss.json</c> was loaded.</summary>
    public WorldBossTable? WorldBoss { get; }

    /// <summary>Gets the server-only event calendar, or <see langword="null"/> when no <c>seasons.json</c> was loaded.</summary>
    public SeasonCalendar? Seasons { get; }

    /// <summary>Gets the festival goods, or <see langword="null"/> when no <c>festival.json</c> was loaded.</summary>
    public FestivalCatalog? Festivals { get; }

    /// <summary>Gets the server-only party rift table, or <see langword="null"/> when no <c>rift.json</c> was loaded.</summary>
    public RiftTable? Rift { get; private init; }

    /// <summary>Gets the vendor service.</summary>
    public VendorExchange Vendor { get; }

    /// <summary>Gets the crafting checkout (station fees).</summary>
    public CraftingCheckout Checkout { get; }

    /// <summary>
    /// Estimates the expected normal-monster kill gold per hour averaged across <c>[<paramref name="minLevel"/>, <paramref name="maxLevel"/>]</c>,
    /// deriving per-level kill cadence from <see cref="EconomyConfig.PlayerModel"/> stage strike counts (<c>2700 / ((strikesPerKill * 0.5) + 18)</c>)
    /// or falling back to <see cref="DesignTargets.KillsPerHour"/> when no stage covers the level (ADR-081).
    /// </summary>
    /// <param name="minLevel">Inclusive lowest monster stage in the band.</param>
    /// <param name="maxLevel">Inclusive highest monster stage in the band.</param>
    /// <returns>Expected normal-monster kill gold per hour across the band.</returns>
    public double EstimateBandKillGoldPerHour(int minLevel, int maxLevel)
    {
        int low = Math.Clamp(minLevel, 1, this.Config.MaxLevel);
        int high = Math.Clamp(Math.Max(minLevel, maxLevel), low, this.Config.MaxLevel);
        double totalGoldPerHour = 0d;
        int sampledLevels = 0;

        for (int level = low; level <= high; level++)
        {
            double tableGoldSum = 0d;
            int tableCount = 0;
            LootContext context = new(level, level);
            foreach (LootTable table in this.Loot.All)
            {
                if (table.Kind == LootSourceKind.Monster &&
                    !table.IsElite &&
                    !table.IsBoss &&
                    table.MinLevel <= level &&
                    level <= table.MaxLevel &&
                    table.GetGoldMean(level) > 0)
                {
                    tableGoldSum += table.ExpectedGoldPerKill(in context);
                    tableCount++;
                }
            }

            if (tableCount == 0)
            {
                continue;
            }

            double killsPerHour = this.Config.DesignTargets.KillsPerHour;
            foreach (PlayerStage stage in this.Config.PlayerModel.Stages)
            {
                if (stage.MinLevel <= level && level <= stage.MaxLevel)
                {
                    killsPerHour = 2700d / ((stage.StrikesPerKill * 0.5d) + 18d);
                    break;
                }
            }

            totalGoldPerHour += tableGoldSum / tableCount * killsPerHour;
            sampledLevels++;
        }

        return sampledLevels > 0 ? totalGoldPerHour / sampledLevels : 0d;
    }

    /// <summary>
    /// Builds the economy from the five JSON documents, with the build-time copies of the shipped <c>enhancement.json</c>
    /// and <c>repair.json</c>
    /// (tests and offline tools; the server uses <see cref="Load(ConfigCatalog)"/>).
    /// </summary>
    /// <param name="itemsJson"><c>items.json</c> text.</param>
    /// <param name="recipesJson"><c>recipes.json</c> text.</param>
    /// <param name="economyJson"><c>economy.json</c> text.</param>
    /// <param name="craftingFeesJson"><c>crafting_fees.json</c> text.</param>
    /// <param name="lootJson"><c>loot.json</c> text.</param>
    /// <returns>The validated economy.</returns>
    /// <exception cref="InvalidDataException">Thrown when any document is malformed or inconsistent.</exception>
    public static GameEconomy Load(string itemsJson, string recipesJson, string economyJson, string craftingFeesJson, string lootJson) =>
        Load(itemsJson, recipesJson, economyJson, craftingFeesJson, lootJson, ItemRules.ReadShippedDocument(EnhancementFile), ItemRules.ReadShippedDocument(RepairFile));

    /// <summary>
    /// Builds the economy from the seven JSON documents, plus the optional trader profiles.
    /// </summary>
    /// <param name="itemsJson"><c>items.json</c> text.</param>
    /// <param name="recipesJson"><c>recipes.json</c> text.</param>
    /// <param name="economyJson"><c>economy.json</c> text.</param>
    /// <param name="craftingFeesJson"><c>crafting_fees.json</c> text.</param>
    /// <param name="lootJson"><c>loot.json</c> text.</param>
    /// <param name="enhancementJson"><c>enhancement.json</c> text.</param>
    /// <param name="repairJson"><c>repair.json</c> text.</param>
    /// <param name="tradersJson"><c>traders.json</c> text, or <see langword="null"/> for no traders.</param>
    /// <param name="enchantmentsJson"><c>enchantments.json</c> text, or <see langword="null"/> for the shipped copy.</param>
    /// <param name="luckyWheelJson"><c>lucky_wheel.json</c> text, or <see langword="null"/> for the shipped copy.</param>
    /// <param name="luckyWheelOddsJson"><c>lucky_wheel_odds.json</c> text, or <see langword="null"/> for no Lucky Wheel odds.</param>
    /// <param name="fishingJson"><c>fishing.json</c> text, or <see langword="null"/> for no fishing.</param>
    /// <param name="treasureJson"><c>treasure.json</c> text, or <see langword="null"/> for no treasure maps.</param>
    /// <param name="itemSetsJson"><c>item_sets.json</c> text, or <see langword="null"/> for the shipped copy.</param>
    /// <param name="towerJson"><c>tower.json</c> text, or <see langword="null"/> for no challenge tower.</param>
    /// <param name="gemsJson"><c>gems.json</c> text, or <see langword="null"/> for the shipped copy.</param>
    /// <param name="worldBossJson"><c>world_boss.json</c> text, or <see langword="null"/> for no world boss.</param>
    /// <param name="seasonsJson"><c>seasons.json</c> text, or <see langword="null"/> for no seasonal events.</param>
    /// <param name="festivalJson"><c>festival.json</c> text, or <see langword="null"/> for no festival goods.</param>
    /// <param name="riftJson"><c>rift.json</c> text, or <see langword="null"/> for no party rifts.</param>
    /// <returns>The validated economy.</returns>
    /// <exception cref="InvalidDataException">Thrown when any document is malformed or inconsistent.</exception>
    public static GameEconomy Load(
        string itemsJson,
        string recipesJson,
        string economyJson,
        string craftingFeesJson,
        string lootJson,
        string enhancementJson,
        string repairJson,
        string? tradersJson = null,
        string? enchantmentsJson = null,
        string? luckyWheelJson = null,
        string? luckyWheelOddsJson = null,
        string? fishingJson = null,
        string? treasureJson = null,
        string? itemSetsJson = null,
        string? towerJson = null,
        string? gemsJson = null,
        string? worldBossJson = null,
        string? seasonsJson = null,
        string? festivalJson = null,
        string? riftJson = null)
    {
        ItemCatalog items = ItemCatalog.LoadFromJson(itemsJson);
        RecipeCatalog recipes = RecipeCatalog.LoadFromJson(recipesJson, items);
        EconomyConfig config = EconomyConfig.LoadFromJson(economyJson);
        CraftingFeeConfig craftingFees = CraftingFeeConfig.LoadFromJson(craftingFeesJson);
        LootCatalog loot = LootCatalog.LoadFromJson(lootJson, items, config);
        EnhancementTable enhancement = EnhancementTable.LoadFromJson(enhancementJson, items);
        RepairTable repair = RepairTable.LoadFromJson(repairJson, items, enhancement);
        TraderCatalog? traders = tradersJson is null ? null : TraderCatalog.LoadFromJson(tradersJson, items, config);
        EnchantmentCatalog enchantments = EnchantmentCatalog.LoadFromJson(enchantmentsJson ?? ItemRules.ReadShippedDocument(EnchantmentsFile), items);
        LuckyWheelTable luckyWheel = LuckyWheelTable.LoadFromJson(luckyWheelJson ?? ItemRules.ReadShippedDocument(LuckyWheelFile), items);
        LuckyWheelOddsTable? luckyWheelOdds = luckyWheelOddsJson is null ? null : LuckyWheelOddsTable.LoadFromJson(luckyWheelOddsJson, luckyWheel);
        FishingTable? fishing = fishingJson is null ? null : FishingTable.LoadFromJson(fishingJson, items);
        TreasureTable? treasure = treasureJson is null ? null : TreasureTable.LoadFromJson(treasureJson, items);
        ItemSetCatalog itemSets = ItemSetCatalog.LoadFromJson(itemSetsJson ?? ItemRules.ReadShippedDocument(ItemSetsFile), items);
        TowerTable? tower = towerJson is null ? null : TowerTable.LoadFromJson(towerJson, items);
        GemCatalog gems = GemCatalog.LoadFromJson(gemsJson ?? ItemRules.ReadShippedDocument(GemsFile), items);
        WorldBossTable? worldBoss = worldBossJson is null ? null : WorldBossTable.LoadFromJson(worldBossJson, items);
        SeasonCalendar? seasons = seasonsJson is null ? null : SeasonCalendar.LoadFromJson(seasonsJson);
        FestivalCatalog? festivals = festivalJson is null ? null : FestivalCatalog.LoadFromJson(festivalJson, items);
        return new GameEconomy(items, recipes, config, craftingFees, loot, enhancement, repair, traders, enchantments, luckyWheel, luckyWheelOdds, fishing, treasure, itemSets, tower, gems, worldBoss, seasons, festivals)
        {
            Rift = riftJson is null ? null : RiftTable.LoadFromJson(riftJson),
        };
    }

    /// <summary>
    /// Builds the economy from the server's config snapshot (<c>ConfigRepository.Catalog</c>), so the server simulates
    /// exactly the bytes it serves to clients.
    /// </summary>
    /// <param name="config">Config snapshot holding <c>items</c>, <c>recipes</c>, <c>economy</c>, <c>crafting_fees</c>, <c>loot</c>, <c>enhancement</c> and <c>repair</c>.</param>
    /// <returns>The validated economy.</returns>
    /// <exception cref="InvalidDataException">Thrown when a document is malformed or inconsistent.</exception>
    /// <exception cref="KeyNotFoundException">Thrown when a document is missing.</exception>
    public static GameEconomy Load(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return Load(
            Read(config, ItemsFile),
            Read(config, RecipesFile),
            Read(config, EconomyFile),
            Read(config, CraftingFeesFile),
            Read(config, LootFile),
            Read(config, EnhancementFile),
            Read(config, RepairFile),
            config.Contains(Path.GetFileNameWithoutExtension(TradersFile)) ? Read(config, TradersFile) : null,
            config.Contains(Path.GetFileNameWithoutExtension(EnchantmentsFile)) ? Read(config, EnchantmentsFile) : null,
            config.Contains(Path.GetFileNameWithoutExtension(LuckyWheelFile)) ? Read(config, LuckyWheelFile) : null,
            config.Contains(Path.GetFileNameWithoutExtension(LuckyWheelOddsFile)) ? Read(config, LuckyWheelOddsFile) : null,
            config.Contains(Path.GetFileNameWithoutExtension(FishingFile)) ? Read(config, FishingFile) : null,
            config.Contains(Path.GetFileNameWithoutExtension(TreasureFile)) ? Read(config, TreasureFile) : null,
            config.Contains(Path.GetFileNameWithoutExtension(ItemSetsFile)) ? Read(config, ItemSetsFile) : null,
            config.Contains(Path.GetFileNameWithoutExtension(TowerTable.FileName)) ? Read(config, TowerTable.FileName) : null,
            config.Contains(Path.GetFileNameWithoutExtension(GemsFile)) ? Read(config, GemsFile) : null,
            config.Contains(Path.GetFileNameWithoutExtension(WorldBossTable.FileName)) ? Read(config, WorldBossTable.FileName) : null,
            config.Contains(Path.GetFileNameWithoutExtension(SeasonCalendar.FileName)) ? Read(config, SeasonCalendar.FileName) : null,
            config.Contains(FestivalCatalog.DocumentName) ? Read(config, FestivalCatalog.FileName) : null,
            config.Contains(Path.GetFileNameWithoutExtension(RiftTable.FileName)) ? Read(config, RiftTable.FileName) : null);
    }

    /// <summary>
    /// Loads the economy from a directory containing the config files.
    /// </summary>
    /// <param name="configDirectory">Directory holding <c>items.json</c>, <c>recipes.json</c>, <c>economy.json</c>, <c>crafting_fees.json</c>, <c>loot.json</c>, <c>enhancement.json</c> and <c>repair.json</c>.</param>
    /// <returns>The validated economy.</returns>
    /// <exception cref="InvalidDataException">Thrown when any document is malformed or inconsistent.</exception>
    /// <exception cref="FileNotFoundException">Thrown when a file is missing.</exception>
    public static GameEconomy LoadFromDirectory(string configDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configDirectory);
        return Load(
            File.ReadAllText(Path.Combine(configDirectory, ItemsFile)),
            File.ReadAllText(Path.Combine(configDirectory, RecipesFile)),
            File.ReadAllText(Path.Combine(configDirectory, EconomyFile)),
            File.ReadAllText(Path.Combine(configDirectory, CraftingFeesFile)),
            File.ReadAllText(Path.Combine(configDirectory, LootFile)),
            File.ReadAllText(Path.Combine(configDirectory, EnhancementFile)),
            File.ReadAllText(Path.Combine(configDirectory, RepairFile)),
            File.Exists(Path.Combine(configDirectory, TradersFile)) ? File.ReadAllText(Path.Combine(configDirectory, TradersFile)) : null,
            File.Exists(Path.Combine(configDirectory, EnchantmentsFile)) ? File.ReadAllText(Path.Combine(configDirectory, EnchantmentsFile)) : null,
            File.Exists(Path.Combine(configDirectory, LuckyWheelFile)) ? File.ReadAllText(Path.Combine(configDirectory, LuckyWheelFile)) : null,
            File.Exists(Path.Combine(configDirectory, LuckyWheelOddsFile)) ? File.ReadAllText(Path.Combine(configDirectory, LuckyWheelOddsFile)) : null,
            File.Exists(Path.Combine(configDirectory, FishingFile)) ? File.ReadAllText(Path.Combine(configDirectory, FishingFile)) : null,
            File.Exists(Path.Combine(configDirectory, TreasureFile)) ? File.ReadAllText(Path.Combine(configDirectory, TreasureFile)) : null,
            File.Exists(Path.Combine(configDirectory, ItemSetsFile)) ? File.ReadAllText(Path.Combine(configDirectory, ItemSetsFile)) : null,
            File.Exists(Path.Combine(configDirectory, TowerTable.FileName)) ? File.ReadAllText(Path.Combine(configDirectory, TowerTable.FileName)) : null,
            File.Exists(Path.Combine(configDirectory, GemsFile)) ? File.ReadAllText(Path.Combine(configDirectory, GemsFile)) : null,
            File.Exists(Path.Combine(configDirectory, WorldBossTable.FileName)) ? File.ReadAllText(Path.Combine(configDirectory, WorldBossTable.FileName)) : null,
            File.Exists(Path.Combine(configDirectory, SeasonCalendar.FileName)) ? File.ReadAllText(Path.Combine(configDirectory, SeasonCalendar.FileName)) : null,
            File.Exists(Path.Combine(configDirectory, FestivalCatalog.FileName)) ? File.ReadAllText(Path.Combine(configDirectory, FestivalCatalog.FileName)) : null,
            File.Exists(Path.Combine(configDirectory, RiftTable.FileName)) ? File.ReadAllText(Path.Combine(configDirectory, RiftTable.FileName)) : null);
    }

    /// <summary>
    /// Searches <paramref name="startDirectory"/> and its ancestors for <c>resources/config</c> (or a <c>config</c>
    /// folder copied next to the binaries) that contains <c>economy.json</c>.
    /// </summary>
    /// <param name="startDirectory">Directory to start from (usually <see cref="AppContext.BaseDirectory"/>).</param>
    /// <returns>The config directory, or <see langword="null"/> when none was found.</returns>
    public static string? FindConfigDirectory(string startDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);
        for (DirectoryInfo? dir = new(startDirectory); dir is not null; dir = dir.Parent)
        {
            string copied = Path.Combine(dir.FullName, "config");
            if (File.Exists(Path.Combine(copied, EconomyFile)))
            {
                return copied;
            }

            string repo = Path.Combine(dir.FullName, "resources", "config");
            if (File.Exists(Path.Combine(repo, EconomyFile)))
            {
                return repo;
            }
        }

        return null;
    }

    private static string Read(ConfigCatalog config, string fileName) =>
        Encoding.UTF8.GetString(config.GetUtf8(Path.GetFileNameWithoutExtension(fileName)));
}
