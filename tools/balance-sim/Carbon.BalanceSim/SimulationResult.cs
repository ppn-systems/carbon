// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.BalanceSim;

/// <summary>Everything one simulated ADR-080 run measured across stages and Dark Fantasy Power Realms.</summary>
internal sealed record SimulationResult
{
    /// <summary>Gets the profile that ran.</summary>
    public required BalanceProfile Profile { get; init; }

    /// <summary>Gets one row per equivalent monster stage reached.</summary>
    public required IReadOnlyList<LevelRow> Levels { get; init; }

    /// <summary>Gets gold faucets and sinks per gear-tier stage band.</summary>
    public required IReadOnlyList<GoldBandRow> GoldBands { get; init; }

    /// <summary>Gets when each gear tier was first worn and complete.</summary>
    public required IReadOnlyList<GearTierRow> GearTiers { get; init; }

    /// <summary>Gets the character snapshot at each equivalent stage (index = stage).</summary>
    public required IReadOnlyList<CharacterLoadout?> Snapshots { get; init; }

    /// <summary>Gets play hours when each Power Realm tier (index = tier 1..12) was reached during the run (0 = beyond run).</summary>
    public required IReadOnlyList<double> RealmReachHours { get; init; }

    /// <summary>Gets cumulative kills when each Power Realm tier (index = tier 1..12) was reached during the run.</summary>
    public required IReadOnlyList<int> RealmReachKills { get; init; }

    /// <summary>Gets the character snapshot captured on breaking through each Power Realm tier (index = tier 1..12).</summary>
    public required IReadOnlyList<CharacterLoadout?> RealmSnapshots { get; init; }

    /// <summary>Gets the highest timed skill rank reached on breaking through each Power Realm tier (index = tier 1..12).</summary>
    public required IReadOnlyList<int> RealmSkillRanks { get; init; }

    /// <summary>Gets the lifetime material counters.</summary>
    public required Stockpile Stock { get; init; }

    /// <summary>Gets the total play hours.</summary>
    public required double TotalHours { get; init; }

    /// <summary>Gets the final combat Power (SM).</summary>
    public required ulong FinalPower { get; init; }

    /// <summary>Gets the final unspent Potential (TN).</summary>
    public required ulong FinalPotential { get; init; }

    /// <summary>Gets the cumulative Potential (TN) spent on direct attributes and skill training.</summary>
    public required ulong FinalSpentPotential { get; init; }

    /// <summary>Gets the current Dark Fantasy Power Realm tier at the end of the run (1..12).</summary>
    public required int FinalRealmTier { get; init; }

    /// <summary>Gets the current Dark Fantasy Power Realm code at the end of the run.</summary>
    public required string FinalRealmCode { get; init; }

    /// <summary>Gets the number of timed skill ranks completed at the Skill Master NPC.</summary>
    public required int SkillsTrained { get; init; }

    /// <summary>Gets the highest timed skill rank reached (0..7).</summary>
    public required int HighestSkillRank { get; init; }

    /// <summary>Gets the boss kills.</summary>
    public required int BossKills { get; init; }

    /// <summary>Gets the boss attempts abandoned (too slow or too deadly).</summary>
    public required int BossAbandoned { get; init; }

    /// <summary>Gets the deaths.</summary>
    public required int Deaths { get; init; }

    /// <summary>Gets the weapons destroyed at the forge.</summary>
    public required int ForgeDestroys { get; init; }
}

/// <summary>One equivalent monster stage of the run.</summary>
/// <param name="Level">Equivalent monster stage.</param>
/// <param name="Power">Combat Power (SM) when the stage was reached.</param>
/// <param name="RealmTier">Active Dark Fantasy Power Realm tier (1..12).</param>
/// <param name="HoursAtReach">Cumulative play hours when the stage was reached.</param>
/// <param name="HoursInLevel">Hours spent at the stage.</param>
/// <param name="Kills">Kills at the stage.</param>
/// <param name="MeanTimeToKill">Mean seconds per kill.</param>
/// <param name="MeanTimeToDie">Mean seconds the character would survive the monsters it fought.</param>
/// <param name="GoldAtReach">Wallet gold when the stage was reached.</param>
/// <param name="Gear">Equipped tiers (weapon/chest/legs/head/feet) at the stage.</param>
/// <param name="WeaponForge">Weapon forge level.</param>
/// <param name="WeaponEnchantLines">Weapon enchant lines.</param>
internal sealed record LevelRow(
    int Level,
    ulong Power,
    int RealmTier,
    double HoursAtReach,
    double HoursInLevel,
    int Kills,
    double MeanTimeToKill,
    double MeanTimeToDie,
    long GoldAtReach,
    string Gear,
    int WeaponForge,
    int WeaponEnchantLines);

/// <summary>Gold flows over an equivalent-stage band.</summary>
/// <param name="MinLevel">First stage.</param>
/// <param name="MaxLevel">Last stage.</param>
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
/// <param name="RequiredLevel">Reference monster stage of the tier's materials.</param>
/// <param name="BandEndLevel">Last stage of the tier's reference band.</param>
/// <param name="AffordableLevel">Stage at which the whole kit was first affordable prior to equipping (0 = equipped immediately).</param>
/// <param name="FirstPieceLevel">Stage at which the first piece was worn (0 = never).</param>
/// <param name="CompleteLevel">Stage at which every slot was this tier or better (0 = never).</param>
/// <param name="CompleteHours">Play hours at completion.</param>
/// <param name="SkippedSlots">Slots that went from a lower tier straight past this one.</param>
/// <param name="ForgeTargetLevel">Stage at which the tier's weapon reached the forge target (0 = never).</param>
/// <param name="FullEnchantLevel">Stage at which the tier's weapon held its full enchant lines (0 = never).</param>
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

/// <summary>Progression and combat snapshot at one of the 12 Dark Fantasy Power Realms (ADR-080).</summary>
/// <param name="Tier">Realm tier 1..12.</param>
/// <param name="Code">Realm identifier code (<c>forsaken_stray</c> .. <c>abyssal_elder_god</c>).</param>
/// <param name="MinPower">Minimum combat Power (SM) required for the realm.</param>
/// <param name="EquivalentStage">Equivalent monster stage at <paramref name="MinPower"/>.</param>
/// <param name="MaxCoreSteps">Per-attribute core step cap unlocked by the realm (0 = unlimited).</param>
/// <param name="MaxSpecialSteps">Per-attribute special step cap unlocked by the realm.</param>
/// <param name="HoursAtReach">Cumulative play hours to reach the realm.</param>
/// <param name="IsSimulated">True when reached inside the kill-by-kill run; false when integrated across endgame stages.</param>
/// <param name="CoreSteps">Total steps allocated across the 6 core attributes.</param>
/// <param name="SpecialSteps">Total steps allocated across the 3 capped special attributes.</param>
/// <param name="SkillRank">Highest timed skill rank unlocked at this realm (0..7).</param>
/// <param name="MaxHealth">Character max health at breakthrough.</param>
/// <param name="RawDps">Character DPS against 0 armor at breakthrough.</param>
/// <param name="NormalTimeToKill">Mean TTK (s) against same-stage normal monsters.</param>
/// <param name="NormalTimeToDie">Mean TTD (s) against same-stage normal monsters.</param>
internal sealed record PowerRealmRow(
    int Tier,
    string Code,
    ulong MinPower,
    int EquivalentStage,
    uint MaxCoreSteps,
    uint MaxSpecialSteps,
    double HoursAtReach,
    bool IsSimulated,
    uint CoreSteps,
    uint SpecialSteps,
    int SkillRank,
    double MaxHealth,
    double RawDps,
    double NormalTimeToKill,
    double NormalTimeToDie);
