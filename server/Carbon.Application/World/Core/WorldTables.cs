// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Data.Registry;
using Carbon.Economy.Death;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Races;
using Carbon.Progression.Skills;
using Carbon.Economy;
using Carbon.Economy.Config;
using Carbon.Economy.Crafting;
using Carbon.Economy.Fishing;
using Carbon.Economy.Loot;
using Carbon.Economy.LuckyWheel;
using Carbon.Economy.Rift;
using Carbon.Economy.Seasons;
using Carbon.Economy.Tower;
using Carbon.Economy.Trading;
using Carbon.Economy.Chests;
using Carbon.Economy.Treasure;
using Carbon.Economy.Vendor;
using Carbon.Economy.WorldBoss;

namespace Carbon.Application.World.Core;

/// <summary>
/// The tables a hot reload replaces (ADR-014), and the only place where it does. A service reads a table when it uses it
/// and keeps no copy, so a tick sees either the old or the new one. Read and swapped under the world lock.
/// </summary>
internal sealed class WorldTables
{
    // A world without an economy runs on the defaults: it still lays things on the ground.
    private static readonly GroundLootConfig s_groundLootWithoutEconomy = new();
    private static readonly AuctionConfig s_auctionWithoutEconomy = new();
    private static readonly MailConfig s_mailWithoutEconomy = new();
    private static readonly GuildConfig s_guildWithoutEconomy = new();

    public WorldTables(
        ItemRules itemRules,
        GameEconomy? economy,
        DefinitionRegistry<ushort, SkillDefinition> skills,
        RaceCatalog races,
        PropHarvestTable propHarvest,
        PropRegrowthRules propRegrowth)
    {
        ArgumentNullException.ThrowIfNull(races);
        ArgumentNullException.ThrowIfNull(propHarvest);
        ArgumentNullException.ThrowIfNull(itemRules);
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(propRegrowth);
        this.ItemRules = itemRules;
        this.TakeApart(economy);
        this.Skills = skills;
        this.Races = races;
        this.PropHarvest = propHarvest;
        this.PropRegrowth = propRegrowth;
    }

    public ItemRules ItemRules { get; private set; }

    // What one load of the economy gives, a table at a time. All are null in a world that runs without one.

    /// <summary>The items the economy was loaded with.</summary>
    public ItemCatalog? Items { get; private set; }

    public LootCatalog? Loot { get; private set; }

    public TraderCatalog? Traders { get; private set; }

    public PriceBook? Prices { get; private set; }

    /// <summary>What a trader buys a basket with.</summary>
    public VendorExchange? Vendor { get; private set; }

    /// <summary>What a craft pays its fee with.</summary>
    public CraftingCheckout? Checkout { get; private set; }

    public HunterIncome? HunterIncome { get; private set; }

    public FishingTable? Fishing { get; private set; }

    public TreasureTable? Treasure { get; private set; }

    public VillageChestTable? VillageChests { get; private set; }

    public TowerTable? Tower { get; private set; }

    public RiftTable? Rift { get; private set; }

    public WorldBossTable? WorldBoss { get; private set; }

    public SeasonCalendar? Seasons { get; private set; }

    public FestivalCatalog? Festivals { get; private set; }

    public LuckyWheelOddsTable? LuckyWheelOdds { get; private set; }

    /// <summary>How long what lies on the ground stays, and whose it is (<c>economy.json</c> <c>groundLoot</c>).</summary>
    public GroundLootConfig GroundLoot { get; private set; } = s_groundLootWithoutEconomy;

    /// <summary>The auction house terms (<c>economy.json</c> <c>auction</c>).</summary>
    public AuctionConfig AuctionTerms { get; private set; } = s_auctionWithoutEconomy;

    /// <summary>The mail terms (<c>economy.json</c> <c>mail</c>).</summary>
    public MailConfig MailTerms { get; private set; } = s_mailWithoutEconomy;

    /// <summary>The guild tunables (<c>economy.json</c> <c>guild</c>, ADR-060).</summary>
    public GuildConfig Guild { get; private set; } = s_guildWithoutEconomy;

    /// <summary>What a death takes (<c>economy.json</c> <c>deathPenalty</c>, ADR-031).</summary>
    public DeathPenaltyConfig? DeathPenalty { get; private set; }

    /// <summary>The bounty board terms (<c>economy.json</c> <c>bounty</c>).</summary>
    public BountyConfig? Bounty { get; private set; }

    /// <summary>What an over-levelled looter loses (<c>economy.json</c> <c>itemDropLevelPenalty</c>).</summary>
    public DropLevelPenaltyConfig? ItemDropLevelPenalty { get; private set; }

    /// <summary>The most a purse holds (<c>economy.json</c> <c>currencies</c>).</summary>
    public CurrencyConfig? Currencies { get; private set; }

    /// <summary>The highest level the price bands reach.</summary>
    public int? MaxLevel { get; private set; }

    public DefinitionRegistry<ushort, SkillDefinition> Skills { get; private set; }

    /// <summary>The playable races (ADR-042).</summary>
    public RaceCatalog Races { get; private set; }

    /// <summary>What a harvested prop gives (<c>props.json</c> <c>harvest</c>).</summary>
    public PropHarvestTable PropHarvest { get; private set; }

    /// <summary>How destroyed props and felled trees come back (<c>props.json</c>, ADR-040).</summary>
    public PropRegrowthRules PropRegrowth { get; private set; }

    /// <summary>A missing economy keeps the item rules of the last one.</summary>
    public void SwapEconomy(GameEconomy? economy)
    {
        this.TakeApart(economy);
        this.ItemRules = economy?.ItemRules ?? this.ItemRules;
    }

    public void SwapSkills(DefinitionRegistry<ushort, SkillDefinition> skills) => this.Skills = skills;

    public void SwapRaces(RaceCatalog races) => this.Races = races;

    public void SwapPropHarvest(PropHarvestTable propHarvest) => this.PropHarvest = propHarvest;

    public void SwapPropRegrowth(PropRegrowthRules propRegrowth) => this.PropRegrowth = propRegrowth;

    // All at once, so a reader never sees one table of the old load beside one of the new.
    private void TakeApart(GameEconomy? economy)
    {
        this.Items = economy?.Items;
        this.Loot = economy?.Loot;
        this.Traders = economy?.Traders;
        this.Prices = economy?.Prices;
        this.Vendor = economy?.Vendor;
        this.Checkout = economy?.Checkout;
        this.HunterIncome = economy?.HunterIncome;
        this.Fishing = economy?.Fishing;
        this.Treasure = economy?.Treasure;
        this.VillageChests = economy?.VillageChests;
        this.Tower = economy?.Tower;
        this.Rift = economy?.Rift;
        this.WorldBoss = economy?.WorldBoss;
        this.Seasons = economy?.Seasons;
        this.Festivals = economy?.Festivals;
        this.LuckyWheelOdds = economy?.LuckyWheelOdds;
        this.GroundLoot = economy?.Config.GroundLoot ?? s_groundLootWithoutEconomy;
        this.AuctionTerms = economy?.Config.Auction ?? s_auctionWithoutEconomy;
        this.MailTerms = economy?.Config.Mail ?? s_mailWithoutEconomy;
        this.Guild = economy?.Config.Guild ?? s_guildWithoutEconomy;
        this.DeathPenalty = economy?.Config.DeathPenalty;
        this.Bounty = economy?.Config.Bounty;
        this.ItemDropLevelPenalty = economy?.Config.ItemDropLevelPenalty;
        this.Currencies = economy?.Config.Currencies;
        this.MaxLevel = economy?.Config.MaxLevel;
    }
}
