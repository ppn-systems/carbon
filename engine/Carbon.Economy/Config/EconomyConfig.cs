// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Economy.Config.Modeling;
using Carbon.Economy.Serialization;
using Carbon.Primitives.Validation;

namespace Carbon.Economy.Config;

/// <summary>
/// Root of <c>resources/config/economy.json</c>: every economy tunable in one place.
/// </summary>
public sealed record EconomyConfig
{
    /// <summary>Gets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets the highest monster level the curves are defined for.</summary>
    public int MaxLevel { get; set; } = 100;

    /// <summary>Gets the wallet caps.</summary>
    public CurrencyConfig Currencies { get; set; } = new();

    /// <summary>Gets the gold faucet rules.</summary>
    public GoldConfig Gold { get; set; } = new();

    /// <summary>Gets the diamond faucet rules.</summary>
    public DiamondConfig Diamond { get; set; } = new();

    /// <summary>Gets the level-difference penalty applied to item drops from lower-level sources.</summary>
    public DropLevelPenaltyConfig ItemDropLevelPenalty { get; set; } = new();

    /// <summary>Gets the vendor price spread.</summary>
    public VendorConfig Vendor { get; set; } = new();

    /// <summary>Gets the owner protection and lifetime of monster kill loot on the ground.</summary>
    public GroundLootConfig GroundLoot { get; set; } = new();

    /// <summary>Gets the gold a player drops on death (ADR-031).</summary>
    public DeathPenaltyConfig DeathPenalty { get; set; } = new();

    /// <summary>Gets the guild founding cost (ADR-060).</summary>
    public GuildConfig Guild { get; set; } = new();

    /// <summary>Gets the auction house terms (ADR-086).</summary>
    public AuctionConfig Auction { get; set; } = new();

    /// <summary>Gets the mail terms (ADR-110).</summary>
    public MailConfig Mail { get; set; } = new();

    /// <summary>Gets the daily bounty limits.</summary>
    public BountyConfig Bounty { get; set; } = new();

    /// <summary>Gets the designed income bands asserted by tests.</summary>
    public DesignTargets DesignTargets { get; set; } = new();

    /// <summary>Gets the engaged-player behaviour used by the balance simulation.</summary>
    public PlayerModel PlayerModel { get; set; } = new();

    /// <summary>
    /// Parses and validates an <c>economy.json</c> document.
    /// </summary>
    /// <param name="json">JSON document text.</param>
    /// <returns>The validated config.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or a tunable is out of range.</exception>
    public static EconomyConfig LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        EconomyConfig config = RuleDocumentReader.Read(json, EconomyJsonContext.Default.EconomyConfig, "economy.json");

        config.Validate();
        return config;
    }

    /// <summary>
    /// Validates every tunable range and the anti-arbitrage invariant (sell price below buy price).
    /// </summary>
    /// <exception cref="InvalidDataException">Thrown when a tunable is out of range.</exception>
    public void Validate()
    {
        Require(this.MaxLevel is >= 1 and <= 1000, "maxLevel must be in [1, 1000]");
        Require(this.Bounty.GoldPerStage is >= 1 and <= 1_000_000, "bounty.goldPerStage must be in [1, 1000000]");
        Require(this.Bounty.MinTicketStage >= 1, "bounty.minTicketStage must be >= 1");
        Require(this.Currencies.GoldCap > 0 && this.Currencies.DiamondCap > 0, "currency caps must be positive");
        Require(this.Guild.CreateGold is >= 0 and <= uint.MaxValue, "guild.createGold must be in [0, 4294967295]");
        Require(this.Guild.IsVaultValid(), "guild.vaultLevels must start at gold 0, grow in gold and give 18 slots and then 9 more a level (at most 54), with at most 254 withdrawals a day");
        Require(this.Auction.IsValid(), "auction needs percents in [0, 100], 1 <= minPrice <= maxPrice <= 4294967295, maxListings in [1, 255] and listingHours in [1, 720]");
        Require(this.Mail.IsValid(), "mail needs non-negative postage, goldPercent in [0, 100], sendsPerDay and inboxSize of at least 1, keepDays in [1, 365] and maxGold in [0, 4294967295]");
        Require(this.Gold.DropChancePercent is >= 0 and <= 100, "gold.dropChancePercent must be in [0, 100]");
        Require(this.Gold.LevelExponent is >= 0d and <= 3d, "gold.levelExponent must be in [0, 3]");
        Require(this.Gold.VariancePercent is >= 0 and <= 100, "gold.variancePercent must be in [0, 100]");
        Require(this.Gold.EliteMultiplier >= 1 && this.Gold.BossMultiplier >= 1, "gold multipliers must be >= 1");
        Require(this.Gold.DistanceBonusPercentPerTier >= 0 && this.Gold.MaxDistanceTier >= 0, "gold distance bonus must be >= 0");
        Require(this.Gold.LowLevelGap >= 0, "gold.lowLevelGap must be >= 0");
        Require(this.Gold.LowLevelChancePercent is >= 0 and <= 100, "gold.lowLevelChancePercent must be in [0, 100]");
        Require(this.Gold.LowLevelMultiplierPercent is >= 0 and <= 100, "gold.lowLevelMultiplierPercent must be in [0, 100]");
        Require(this.Diamond.LevelBonusPercentPerLevel >= 0, "diamond.levelBonusPercentPerLevel must be >= 0");
        Require(this.Diamond.EliteMultiplier >= 1 && this.Diamond.BossMultiplier >= 1, "diamond multipliers must be >= 1");
        Require(this.Diamond.DistanceBonusPercentPerTier >= 0, "diamond.distanceBonusPercentPerTier must be >= 0");
        Require(this.Diamond.MaxChancePpm is > 0 and <= 1_000_000, "diamond.maxChancePpm must be in (0, 1000000]");
        Require(
            !this.Diamond.Pity.Enabled
            || (this.Diamond.Pity.SoftStartKills > 0 && this.Diamond.Pity.HardCapKills > this.Diamond.Pity.SoftStartKills && this.Diamond.Pity.StepPpm >= 0),
            "diamond.pity requires 0 < softStartKills < hardCapKills and stepPpm >= 0");
        Require(this.ItemDropLevelPenalty is not null, "itemDropLevelPenalty must be present");
        Require(this.ItemDropLevelPenalty!.GraceGap >= 0, "itemDropLevelPenalty.graceGap must be >= 0");
        Require(
            this.ItemDropLevelPenalty.PenaltyPercentPerLevel is >= 0 and <= 100,
            "itemDropLevelPenalty.penaltyPercentPerLevel must be in [0, 100]");
        Require(
            this.ItemDropLevelPenalty.MinPercent is >= 0 and <= 100,
            "itemDropLevelPenalty.minPercent must be in [0, 100]");
        Require(this.Vendor.BuyMarkupPercent >= 1, "vendor.buyMarkupPercent must be >= 1");
        Require(
            this.Vendor.SellRatioPercent >= 0 && this.Vendor.SellRatioPercent < this.Vendor.BuyMarkupPercent,
            "vendor.sellRatioPercent must be >= 0 and below buyMarkupPercent (otherwise buy-then-sell mints gold)");
        Require(
            this.GroundLoot.KillLootLifetimeSeconds is >= 1 and <= 3600
            && this.GroundLoot.OwnerProtectionSeconds >= 0
            && this.GroundLoot.OwnerProtectionSeconds <= this.GroundLoot.KillLootLifetimeSeconds,
            "groundLoot needs 1 <= killLootLifetimeSeconds <= 3600 and 0 <= ownerProtectionSeconds <= killLootLifetimeSeconds");
        Require(
            this.DeathPenalty.MinLevel >= 1 && this.DeathPenalty.DropPercent is >= 0 and <= 100
            && this.DeathPenalty.FloorGoldPerLevel >= 0 && this.DeathPenalty.CapGoldPerLevel >= this.DeathPenalty.FloorGoldPerLevel,
            "deathPenalty needs minLevel >= 1, dropPercent in [0, 100] and 0 <= floorGoldPerLevel <= capGoldPerLevel");
        Require(
            this.DeathPenalty.GoldPerPile >= 1 && this.DeathPenalty.MaxPiles is >= 1 and <= Death.DeathGoldPenalty.MaxPilesLimit,
            "deathPenalty needs goldPerPile >= 1 and maxPiles in [1, 16]");
        Require(
            this.DeathPenalty.LootLifetimeSeconds is >= 1 and <= 3600
            && this.DeathPenalty.OwnerProtectionSeconds >= 0
            && this.DeathPenalty.OwnerProtectionSeconds <= this.DeathPenalty.LootLifetimeSeconds
            && this.DeathPenalty.InPlaceReviveDiamonds >= 0,
            "deathPenalty needs 1 <= lootLifetimeSeconds <= 3600, 0 <= ownerProtectionSeconds <= lootLifetimeSeconds, and inPlaceReviveDiamonds >= 0");
        this.ValidateConsumablePriceBands();
        Require(this.DesignTargets.KillsPerHour > 0, "designTargets.killsPerHour must be positive");
        Require(this.DesignTargets.InflationSlope.Min <= this.DesignTargets.InflationSlope.Max, "designTargets.inflationSlope min must be <= max");
        this.ValidateWayUp();
        Require(
            this.PlayerModel.SellLootPercent is >= 0 and <= 100 && this.PlayerModel.RepairBelowPercent is >= 0 and <= 100
            && this.PlayerModel.CraftsPerHour >= 0,
            "playerModel percents must be in [0, 100] and craftsPerHour >= 0");
        foreach (PlayerStage stage in this.PlayerModel.Stages)
        {
            Require(stage.MinLevel >= 1 && stage.MaxLevel >= stage.MinLevel && stage.StrikesPerKill >= 1, "playerModel.stages need 1 <= minLevel <= maxLevel and strikesPerKill >= 1");
            foreach (ConsumableUse use in stage.Consumables)
            {
                Require(use.Item.Length > 0 && use.PerHour >= 0, "playerModel consumables need an item and perHour >= 0");
            }
        }
    }

    /// <summary>Returns the consumable price percentage for a buyer at <paramref name="level"/> (100 outside every band).</summary>
    /// <param name="level">Buyer level (0 = unknown).</param>
    /// <returns>The price percentage.</returns>
    public int GetConsumablePricePercent(int level)
    {
        foreach (PriceBand band in this.Vendor.ConsumablePriceBands)
        {
            if (band.MinLevel <= level && level <= band.MaxLevel)
            {
                return band.Percent;
            }
        }

        return 100;
    }

    private void ValidateConsumablePriceBands()
    {
        IReadOnlyList<PriceBand> bands = this.Vendor.ConsumablePriceBands;
        for (int i = 0; i < bands.Count; i++)
        {
            // Percent >= 100 keeps the anti-arbitrage invariant: the sell price (base x sellRatio) stays below any buy price.
            Require(
                bands[i].MinLevel >= 1 && bands[i].MaxLevel >= bands[i].MinLevel && bands[i].Percent >= 100,
                "vendor.consumablePriceBands need 1 <= minLevel <= maxLevel and percent >= 100");
            for (int j = 0; j < i; j++)
            {
                Require(
                    bands[i].MaxLevel < bands[j].MinLevel || bands[i].MinLevel > bands[j].MaxLevel,
                    "vendor.consumablePriceBands must not overlap");
            }
        }
    }

    private void ValidateWayUp()
    {
        if (this.DesignTargets.WayUp is not { } wayUp)
        {
            return;
        }

        Require(wayUp.RealmHours.Count > 0, "designTargets.wayUp.realmHours must name a realm");
        foreach (KeyValuePair<int, double> realm in wayUp.RealmHours)
        {
            Require(realm.Key >= 1 && realm.Value > 0d, "designTargets.wayUp.realmHours needs a realm tier >= 1 and hours > 0");
        }

        Require(wayUp.RealmHoursTolerance is > 0d and < 1d, "designTargets.wayUp.realmHoursTolerance must be in (0, 1)");
        Require(wayUp.JudgedStageHours > 0d, "designTargets.wayUp.judgedStageHours must be positive");
        Require(wayUp.StageOverNeighbours >= 1d, "designTargets.wayUp.stageOverNeighbours must be >= 1");
        Require(wayUp.VeinShare is > 0d and <= 1d, "designTargets.wayUp.veinShare must be in (0, 1]");
        Require(wayUp.KitOreHours > 0d, "designTargets.wayUp.kitOreHours must be positive");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException($"economy.json: {message}.");
        }
    }
}
