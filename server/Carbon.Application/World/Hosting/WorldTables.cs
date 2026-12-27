// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Data.Registry;
using Carbon.Items.Catalog;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Races;
using Carbon.Progression.Skills;
using Carbon.Economy;
using Carbon.Economy.Config;

namespace Carbon.Application.World.Hosting;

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
        this.Economy = economy;
        this.Skills = skills;
        this.Races = races;
        this.PropHarvest = propHarvest;
        this.PropRegrowth = propRegrowth;
    }

    public ItemRules ItemRules { get; private set; }

    /// <summary><see langword="null"/> when the world runs without an economy.</summary>
    public GameEconomy? Economy { get; private set; }

    /// <summary>How long what lies on the ground stays, and whose it is (<c>economy.json</c> <c>groundLoot</c>).</summary>
    public GroundLootConfig GroundLoot => this.Economy?.Config.GroundLoot ?? s_groundLootWithoutEconomy;

    /// <summary>The auction house terms (<c>economy.json</c> <c>auction</c>).</summary>
    public AuctionConfig AuctionTerms => this.Economy?.Config.Auction ?? s_auctionWithoutEconomy;

    /// <summary>The mail terms (<c>economy.json</c> <c>mail</c>).</summary>
    public MailConfig MailTerms => this.Economy?.Config.Mail ?? s_mailWithoutEconomy;

    /// <summary>The guild tunables (<c>economy.json</c> <c>guild</c>, ADR-060).</summary>
    public GuildConfig Guild => this.Economy?.Config.Guild ?? s_guildWithoutEconomy;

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
        this.Economy = economy;
        this.ItemRules = economy?.ItemRules ?? this.ItemRules;
    }

    public void SwapSkills(DefinitionRegistry<ushort, SkillDefinition> skills) => this.Skills = skills;

    public void SwapRaces(RaceCatalog races) => this.Races = races;

    public void SwapPropHarvest(PropHarvestTable propHarvest) => this.PropHarvest = propHarvest;

    public void SwapPropRegrowth(PropRegrowthRules propRegrowth) => this.PropRegrowth = propRegrowth;
}
