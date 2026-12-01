// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.BalanceSim;

/// <summary>Everything one simulated run of L1 → target level measured.</summary>
internal sealed record SimulationResult
{
    /// <summary>Gets the profile that ran.</summary>
    public required BalanceProfile Profile { get; init; }

    /// <summary>Gets one row per level reached.</summary>
    public required IReadOnlyList<LevelRow> Levels { get; init; }

    /// <summary>Gets gold faucets and sinks per gear-tier level band.</summary>
    public required IReadOnlyList<GoldBandRow> GoldBands { get; init; }

    /// <summary>Gets when each gear tier was affordable, first worn and complete.</summary>
    public required IReadOnlyList<GearTierRow> GearTiers { get; init; }

    /// <summary>Gets the character at each level (after that level's first upgrade pass), index = level.</summary>
    public required IReadOnlyList<CharacterLoadout?> Snapshots { get; init; }

    /// <summary>Gets the lifetime material counters.</summary>
    public required Stockpile Stock { get; init; }

    /// <summary>Gets the total play hours.</summary>
    public required double TotalHours { get; init; }

    /// <summary>Gets the boss kills.</summary>
    public required int BossKills { get; init; }

    /// <summary>Gets the boss attempts abandoned (too slow or too deadly).</summary>
    public required int BossAbandoned { get; init; }

    /// <summary>Gets the deaths.</summary>
    public required int Deaths { get; init; }

    /// <summary>Gets the weapons destroyed at the forge.</summary>
    public required int ForgeDestroys { get; init; }
}

/// <summary>One level of the run.</summary>
/// <param name="Level">Level.</param>
/// <param name="HoursAtReach">Cumulative play hours when the level was reached.</param>
/// <param name="HoursInLevel">Hours spent at the level.</param>
/// <param name="Kills">Kills at the level.</param>
/// <param name="MeanTimeToKill">Mean seconds per kill.</param>
/// <param name="MeanTimeToDie">Mean seconds the character would survive the monsters it fought.</param>
/// <param name="GoldAtReach">Wallet gold when the level was reached.</param>
/// <param name="Gear">Equipped tiers (weapon/head/chest/legs/feet) at the level.</param>
/// <param name="WeaponForge">Weapon forge level.</param>
/// <param name="WeaponEnchantLines">Weapon enchant lines.</param>
internal sealed record LevelRow(
    int Level,
    double HoursAtReach,
    double HoursInLevel,
    int Kills,
    double MeanTimeToKill,
    double MeanTimeToDie,
    long GoldAtReach,
    string Gear,
    int WeaponForge,
    int WeaponEnchantLines);

/// <summary>Gold flows over a level band.</summary>
/// <param name="MinLevel">First level.</param>
/// <param name="MaxLevel">Last level.</param>
/// <param name="Hours">Play hours in the band.</param>
/// <param name="MonsterGold">Gold looted.</param>
/// <param name="VendorSales">Gold from selling.</param>
/// <param name="CraftingFees">Station fees.</param>
/// <param name="VendorBuys">Vendor purchases (materials, fuel, consumables).</param>
/// <param name="Repairs">Repairs.</param>
/// <param name="Forge">Forge fees.</param>
/// <param name="Enchanting">Enchant fees.</param>
/// <param name="DeathLoss">Gold dropped on death.</param>
/// <param name="GoldAtEnd">Wallet at the band's end.</param>
internal sealed record GoldBandRow(
    int MinLevel,
    int MaxLevel,
    double Hours,
    long MonsterGold,
    long VendorSales,
    long CraftingFees,
    long VendorBuys,
    long Repairs,
    long Forge,
    long Enchanting,
    long DeathLoss,
    long GoldAtEnd)
{
    /// <summary>Gets the gold in.</summary>
    public long Faucets => this.MonsterGold + this.VendorSales;

    /// <summary>Gets the gold out.</summary>
    public long Sinks => this.CraftingFees + this.VendorBuys + this.Repairs + this.Forge + this.Enchanting + this.DeathLoss;

    /// <summary>Gets the net gold per hour.</summary>
    public double NetPerHour => this.Hours <= 0d ? 0d : (this.Faucets - this.Sinks) / this.Hours;

    /// <summary>Gets the share of faucet gold the sinks removed.</summary>
    public double SinkShare => this.Faucets <= 0 ? 0d : (double)this.Sinks / this.Faucets;
}

/// <summary>When a gear tier came within reach.</summary>
/// <param name="Tier">Tier 1..6.</param>
/// <param name="RequiredLevel">Required level of the tier's kit (its highest piece).</param>
/// <param name="BandEndLevel">Last level of the tier's band (the next tier's required level − 1).</param>
/// <param name="AffordableLevel">Level at which the whole kit was first affordable (0 = never before it was worn).</param>
/// <param name="FirstPieceLevel">Level at which the first piece was worn (0 = never).</param>
/// <param name="CompleteLevel">Level at which every slot was this tier or better (0 = never).</param>
/// <param name="CompleteHours">Play hours at completion.</param>
/// <param name="SkippedSlots">Slots that went from a lower tier straight past this one.</param>
/// <param name="ForgeTargetLevel">Level at which the tier's weapon reached the forge target (0 = never).</param>
/// <param name="FullEnchantLevel">Level at which the tier's weapon held its full enchant lines (0 = never).</param>
internal sealed record GearTierRow(
    int Tier,
    int RequiredLevel,
    int BandEndLevel,
    int AffordableLevel,
    int FirstPieceLevel,
    int CompleteLevel,
    double CompleteHours,
    int SkippedSlots,
    int ForgeTargetLevel,
    int FullEnchantLevel);
