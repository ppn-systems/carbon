// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.BalanceSim;

/// <summary>
/// How the simulated "average" character plays. These are behaviour assumptions, not game rules: every rule (XP, loot,
/// stats, mitigation, forge, enchant, repair, prices) comes from the config through the engine.
/// </summary>
internal sealed record BalanceProfile
{
    /// <summary>Gets the standard profile: an engaged solo melee/hybrid player.</summary>
    public static BalanceProfile Standard { get; } = new();

    /// <summary>Gets the CI profile: the standard player with fewer Monte Carlo trials.</summary>
    public static BalanceProfile Fast { get; } = new() { Name = "fast", UpgradeTrials = 24 };

    /// <summary>Gets the profile name.</summary>
    public string Name { get; init; } = "standard";

    /// <summary>Gets the seconds a bounty costs beside its kills: taking it and claiming it at a board.</summary>
    public double BountyTripSeconds { get; init; } = 120d;

    /// <summary>Gets the seconds to reach a boss or elite a bounty names.</summary>
    public double BossSearchSeconds { get; init; } = 600d;

    /// <summary>Gets the run key label: the same label always rolls the same game (the simulator's seed).</summary>
    public ulong RunKey { get; init; } = 22UL;

    /// <summary>Gets the equivalent monster stage the kill-by-kill run stops at (155 crosses Power Realm 8, 250M+ SM).</summary>
    public int TargetLevel { get; init; } = 155;

    /// <summary>Gets the seconds between fights: finding the next target, looting and resting.</summary>
    public double SecondsBetweenKills { get; init; } = 18d;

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
    /// Gets the base seconds per weapon swing before attack speed: <c>max(10, tickRate / 2)</c> ticks at 30 Hz
    /// (<c>PlayerActionService.GetAttackCooldownTicks</c>, server code the tool may not reference; pinned by
    /// <c>BalanceSimMirrorTests</c> in the host tests).
    /// </summary>
    public double BaseSwingSeconds { get; init; } = 0.5d;

    /// <summary>
    /// Gets the target Potential (TN) share across the 9 direct attributes (ADR-080):
    /// maxHealth, maxMana, attack, spellPower, defense, magicResist, maxStamina, critical, agility.
    /// </summary>
    public IReadOnlyList<double> AttributeSplit { get; init; } = [0.24d, 0.03d, 0.36d, 0.0d, 0.14d, 0.03d, 0.04d, 0.08d, 0.08d];

    /// <summary>Gets the world harvestables &amp; vein ores gathered per gathering hour and the stage a player can reach them.</summary>
    public IReadOnlyList<VeinRate> Veins { get; init; } =
    [
        new("plant_fiber", 1, 90d),
        new("wood_log", 1, 60d),
        new("copper_ore", 1, 60d),
        new("iron_ore", 8, 48d),
        new("gold_ore", 20, 24d),
        new("silverthorn_ore", 35, 32d),
        new("emberite_ore", 55, 16d),
        new("starfall_ore", 75, 4d),
    ];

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

/// <summary>Ore mined from veins.</summary>
/// <param name="Ore">Ore item code.</param>
/// <param name="MinLevel">Level from which the player mines it.</param>
/// <param name="PerGatherHour">Ore units per hour of mining.</param>
internal sealed record VeinRate(string Ore, int MinLevel, double PerGatherHour);
