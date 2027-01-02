// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Data;

namespace Carbon.BalanceSim;

/// <summary>
/// How the simulated "average" character plays. These are behaviour assumptions, not game rules: every rule (XP, loot,
/// stats, mitigation, forge, enchant, repair, prices) comes from the config through the engine.
/// </summary>
internal sealed record BalanceProfile
{
    /// <summary>Gets the standard profile: an engaged solo melee/hybrid player.</summary>
    public static BalanceProfile Standard { get; } = new() { OtherJudgedKeys = [1UL, 2UL, 3UL, 4UL] };

    /// <summary>Gets the CI profile: the standard player with fewer Monte Carlo trials.</summary>
    public static BalanceProfile Fast { get; } = new() { Name = "fast", UpgradeTrials = 24 };

    /// <summary>Gets the profile name.</summary>
    public string Name { get; init; } = "standard";

    /// <summary>Gets the seconds a bounty costs beside its kills: taking it and claiming it at a board.</summary>
    public double BountyTripSeconds { get; init; } = 120d;

    /// <summary>Gets the seconds to reach a boss or elite a bounty names.</summary>
    public double BossSearchSeconds { get; init; } = 600d;

    /// <summary>
    /// Gets the seconds a contract on a species of the underworld costs beside its kills: the way down through a mine to
    /// its region and back.
    /// </summary>
    public double UnderworldTripSeconds { get; init; } = 600d;

    /// <summary>Gets the run key label: the same label always rolls the same game (the simulator's seed).</summary>
    public ulong RunKey { get; init; } = 22UL;

    /// <summary>
    /// Gets the keys that are run beside <see cref="RunKey"/> to judge the way up, which is judged on the median of all of
    /// them. The report itself shows the run of <see cref="RunKey"/>.
    /// </summary>
    public IReadOnlyList<ulong> OtherJudgedKeys { get; init; } = [];

    /// <summary>Gets the equivalent monster stage the kill-by-kill run stops at (155 crosses Power Realm 8, 250M+ SM).</summary>
    public int TargetLevel { get; init; } = 155;

    /// <summary>Gets the hours an active player plays in a week.</summary>
    public double HoursPerWeek { get; init; } = 15d;

    /// <summary>
    /// Gets the seconds that pass in the world for each second played: what a skill in training advances by, as it goes on
    /// while the player is away.
    /// </summary>
    public double CalendarSecondsPerPlaySecond => 7d * 24d / this.HoursPerWeek;

    /// <summary>Gets the seconds between fights: finding the next target, looting and resting.</summary>
    public double SecondsBetweenKills { get; init; } = 18d;

    /// <summary>
    /// How far round their hunting ground below a hero tends the chests of the ruins, in tiles (ADR-227 D12): each is opened
    /// once each time it fills. The walk to one is not measured, which makes the hour richer than it is.
    /// </summary>
    public double RuinReachTiles { get; init; } = 120d;

    /// <summary>Gets the share of play time spent fighting.</summary>
    public double CombatShare { get; init; } = 0.75d;

    /// <summary>Gets the share of play time spent mining veins (the rest is town: crafting, selling, repairs).</summary>
    public double GatherShare { get; init; } = 0.15d;

    /// <summary>Gets the share of kills made at night (night is 19:00–05:00 in <c>spawning.json</c>).</summary>
    public double NightShare { get; init; } = 10d / 24d;

    /// <summary>
    /// Gets the deaths per hour of a player whose fights are as dangerous as the reference (time-to-kill half of
    /// time-to-die); scaled with the actual danger (between a quarter and three times).
    /// </summary>
    public double BaseDeathsPerHour { get; init; } = 0.2d;

    /// <summary>Gets the time lost to a death (respawn and walk back).</summary>
    public double DeathDowntimeSeconds { get; init; } = 90d;

    /// <summary>Gets the boss lair attempts per hour (a lair respawns every 30 minutes; most players do not camp it).</summary>
    public double BossAttemptsPerHour { get; init; } = 0.25d;

    /// <summary>Gets the longest boss fight the party commits to; a slower kill is abandoned.</summary>
    public double MaxBossFightSeconds { get; init; } = 600d;

    /// <summary>
    /// Gets the target Potential (TN) share across the 9 direct attributes (ADR-080):
    /// maxHealth, maxMana, attack, spellPower, defense, magicResist, maxStamina, critical, agility.
    /// </summary>
    public IReadOnlyList<double> AttributeSplit { get; init; } = [0.24d, 0.03d, 0.36d, 0.0d, 0.14d, 0.03d, 0.04d, 0.08d, 0.08d];

    /// <summary>
    /// Gets the veins, bushes and trees the player works, the stage it reaches each and how many it finishes per gathering
    /// hour. What each gives is the yield of <c>props.json</c> (<see cref="VeinField"/>).
    /// </summary>
    public IReadOnlyList<VeinRate> Veins { get; init; } =
    [
        new(MapPropKind.DryBush, 1, 45d),
        new(MapPropKind.OakTree, 1, 20d),
        new(MapPropKind.CopperVein, 1, 30d),
        new(MapPropKind.IronVein, 8, 24d),
        new(MapPropKind.GoldVein, 20, 12d),
        new(MapPropKind.SilverVein, 35, 16d),
        new(MapPropKind.EmberiteVein, 55, 8d),
        new(MapPropKind.StarfallVein, 75, 2d),
    ];

    /// <summary>
    /// Gets how many of each vein that only the underworld holds, or that the surface list leaves out, are finished per
    /// gathering hour (ADR-227 D11). The ores of the list above keep their rate below.
    /// </summary>
    public IReadOnlyList<VeinRate> BelowVeins { get; init; } =
    [
        new(MapPropKind.CoalDeposit, 1, 30d),
        new(MapPropKind.CrystalCluster, 1, 16d),
        new(MapPropKind.GeodeBoulder, 1, 10d),
        new(MapPropKind.GlowcapBed, 1, 45d),
        new(MapPropKind.PearlClam, 1, 35d),
        new(MapPropKind.ResonantVein, 1, 10d),
        new(MapPropKind.SlagheartVein, 1, 10d),
    ];

    /// <summary>
    /// Gets the great rocks a player breaks in an hour of mining (ADR-228): one who walks from rock to rock, well above
    /// what the few rocks among the ore of one mine give.
    /// </summary>
    public double GreatRocksPerHour { get; init; } = 8d;

    /// <summary>
    /// Gets the share of kills spent on the monster that drops a missing gear material (at the best level up to the
    /// character's own), instead of same-level monsters, while such a material is missing.
    /// </summary>
    public double FarmShare { get; init; } = 0.85d;

    /// <summary>Gets the party size at boss lairs: the fight splits damage taken and dealt, every member loots.</summary>
    public int BossPartySize { get; init; } = 4;

    /// <summary>Gets the minutes between upgrade passes (crafting, forging, enchanting, selling, mining, bosses).</summary>
    public double TickMinutes { get; init; } = 10d;

    /// <summary>Gets the forge level the player pushes the weapon to.</summary>
    public int ForgeTarget { get; init; } = 10;

    /// <summary>Gets the hours of net income the player keeps in reserve before forging or enchanting.</summary>
    public double ReserveHours { get; init; } = 1d;

    /// <summary>Gets the Monte Carlo trials per tier for the +10 and full-enchant cost tables.</summary>
    public int UpgradeTrials { get; init; } = 120;
}
