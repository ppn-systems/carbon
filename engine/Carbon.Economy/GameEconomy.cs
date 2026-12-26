// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
using Carbon.Economy.Seasons;
using Carbon.Economy.Tower;
using Carbon.Economy.Trading;
using Carbon.Economy.Treasure;
using Carbon.Economy.Vendor;
using Carbon.Economy.WorldBoss;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Primitives.IO;

namespace Carbon.Economy;

/// <summary>
/// The validated economy data set the server loads at boot from <c>resources/config</c>:
/// items, recipes, tunables and loot tables plus the services built on them.
/// </summary>
public sealed class GameEconomy
{
    /// <summary>File name of the economy tunables.</summary>
    public const string EconomyFile = "economy.json";

    /// <summary>File name of the station fees, synced to clients (ADR-115).</summary>
    public const string CraftingFeesFile = CraftingFeeConfig.FileName;

    /// <summary>File name of the loot tables.</summary>
    public const string LootFile = "loot.json";

    private GameEconomy(ItemRules itemRules, EconomyConfig config, CraftingFeeConfig craftingFees, LootCatalog loot, TraderCatalog? traders)
    {
        this.ItemRules = itemRules;
        this.Config = config;
        this.Loot = loot;
        this.Traders = traders;
        this.Prices = new PriceBook(itemRules.ItemCatalog, config, craftingFees, traders);
        this.Vendor = new VendorExchange(this.Prices);
        this.Checkout = new CraftingCheckout(this.Prices);
    }

    /// <summary>Gets the item catalog.</summary>
    public ItemCatalog Items => this.ItemRules.ItemCatalog;

    /// <summary>Gets the recipe catalog.</summary>
    public RecipeCatalog Recipes => this.ItemRules.RecipeCatalog;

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
    public LuckyWheelOddsTable? LuckyWheelOdds { get; private init; }

    /// <summary>Gets the server-only fishing table, or <see langword="null"/> when no <c>fishing.json</c> was loaded.</summary>
    public FishingTable? Fishing { get; private init; }

    /// <summary>Gets the server-only treasure table, or <see langword="null"/> when no <c>treasure.json</c> was loaded.</summary>
    public TreasureTable? Treasure { get; private init; }

    /// <summary>Gets the server-only challenge tower table, or <see langword="null"/> when no <c>tower.json</c> was loaded.</summary>
    public TowerTable? Tower { get; private init; }

    /// <summary>Gets the server-only world boss table, or <see langword="null"/> when no <c>world_boss.json</c> was loaded.</summary>
    public WorldBossTable? WorldBoss { get; private init; }

    /// <summary>Gets the server-only event calendar, or <see langword="null"/> when no <c>seasons.json</c> was loaded.</summary>
    public SeasonCalendar? Seasons { get; private init; }

    /// <summary>Gets the festival goods, or <see langword="null"/> when no <c>festival.json</c> was loaded.</summary>
    public FestivalCatalog? Festivals { get; private init; }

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
    /// Builds the economy from the documents <paramref name="document"/> gives. Items, recipes, economy, crafting fees,
    /// loot, enhancement and repair must be there; the shipped copy stands in for enchantments, the Lucky Wheel, item sets
    /// and gems; every other one is left out of the economy when there is none.
    /// </summary>
    /// <param name="document">Gives the text of a document by its file name, or <see langword="null"/> when there is none.</param>
    /// <returns>The validated economy.</returns>
    /// <exception cref="InvalidDataException">Thrown when a needed document is missing, or any is malformed or inconsistent.</exception>
    public static GameEconomy Load(Func<string, string?> document)
    {
        ArgumentNullException.ThrowIfNull(document);
        ItemRules rules = ItemRulesCompiler.Compile(document);
        ItemCatalog items = rules.ItemCatalog;
        EconomyConfig config = EconomyConfig.LoadFromJson(ItemRulesCompiler.Require(document, EconomyFile));
        CraftingFeeConfig craftingFees = CraftingFeeConfig.LoadFromJson(ItemRulesCompiler.Require(document, CraftingFeesFile));
        LootCatalog loot = LootCatalog.LoadFromJson(ItemRulesCompiler.Require(document, LootFile), items, config);
        TraderCatalog? traders = document(TraderCatalog.FileName) is { } tradersJson ? TraderCatalog.LoadFromJson(tradersJson, items, config) : null;
        return new GameEconomy(rules, config, craftingFees, loot, traders)
        {
            LuckyWheelOdds = document(LuckyWheelOddsTable.FileName) is { } odds ? LuckyWheelOddsTable.LoadFromJson(odds, rules.LuckyWheel) : null,
            Fishing = document(FishingTable.FileName) is { } fishing ? FishingTable.LoadFromJson(fishing, items) : null,
            Treasure = document(TreasureTable.FileName) is { } treasure ? TreasureTable.LoadFromJson(treasure, items) : null,
            Tower = document(TowerTable.FileName) is { } tower ? TowerTable.LoadFromJson(tower, items) : null,
            WorldBoss = document(WorldBossTable.FileName) is { } worldBoss ? WorldBossTable.LoadFromJson(worldBoss, items) : null,
            Seasons = document(SeasonCalendar.FileName) is { } seasons ? SeasonCalendar.LoadFromJson(seasons) : null,
            Festivals = document(FestivalCatalog.FileName) is { } festivals ? FestivalCatalog.LoadFromJson(festivals, items) : null,
            Rift = document(RiftTable.FileName) is { } rift ? RiftTable.LoadFromJson(rift) : null,
        };
    }

    /// <summary>
    /// Builds the economy from the server's config snapshot (<c>ConfigRepository.Catalog</c>), so the server simulates
    /// exactly the bytes it serves to clients.
    /// </summary>
    /// <param name="config">Config snapshot.</param>
    /// <returns>The validated economy.</returns>
    /// <exception cref="InvalidDataException">Thrown when a needed document is missing, or any is malformed or inconsistent.</exception>
    public static GameEconomy Load(ConfigCatalog config) => Load(DocumentsOf(config));

    /// <summary>Loads the economy from a directory containing the config files.</summary>
    /// <param name="configDirectory">Directory holding the config documents.</param>
    /// <returns>The validated economy.</returns>
    /// <exception cref="InvalidDataException">Thrown when a needed file is missing, or any is malformed or inconsistent.</exception>
    public static GameEconomy LoadFromDirectory(string configDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configDirectory);
        return Load(fileName =>
        {
            string path = Path.Combine(configDirectory, fileName);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        });
    }

    /// <summary>Gives the documents of a config snapshot by their file names.</summary>
    /// <param name="config">Config snapshot.</param>
    /// <returns>The text of a document, or <see langword="null"/> when the snapshot has none.</returns>
    public static Func<string, string?> DocumentsOf(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return fileName => config.TryGet(Path.GetFileNameWithoutExtension(fileName), out ConfigCatalogEntry? entry)
            ? Encoding.UTF8.GetString(entry.Utf8.Span)
            : null;
    }

    /// <summary>
    /// Searches <paramref name="startDirectory"/> and its ancestors for <c>resources/config</c> (or a <c>config</c>
    /// folder copied next to the binaries) that contains <c>economy.json</c>.
    /// </summary>
    /// <param name="startDirectory">Directory to start from (usually <see cref="AppContext.BaseDirectory"/>).</param>
    /// <returns>The config directory, or <see langword="null"/> when none was found.</returns>
    public static string? FindConfigDirectory(string startDirectory) =>
        ConfigDirectoryLocator.Find(startDirectory, EconomyFile);
}
