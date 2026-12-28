// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Economy.WorldBoss;

/// <summary>Root of <c>world_boss.json</c> (server-only, ADR-102).</summary>
public sealed class WorldBossDocument
{
    /// <summary>Document version.</summary>
    public int Version { get; init; }

    /// <summary>Seconds between appearances.</summary>
    public int PeriodSeconds { get; init; }

    /// <summary>Warning before an appearance.</summary>
    public int AnnounceSeconds { get; init; }

    /// <summary>How long the boss stays.</summary>
    public int DurationSeconds { get; init; }

    /// <summary>Nearest spot to the Overworld spawn point.</summary>
    public int MinSpawnTiles { get; init; }

    /// <summary>Farthest spot from the spawn point.</summary>
    public int MaxSpawnTiles { get; init; }

    /// <summary>Distance kept from a village.</summary>
    public int VillageMarginTiles { get; init; }

    /// <summary>Distance kept from player structures.</summary>
    public int StructureClearanceTiles { get; init; }

    /// <summary>How far the boss may be led.</summary>
    public int LeashTiles { get; init; }

    /// <summary>Lowest boss level.</summary>
    public int MinLevel { get; init; }

    /// <summary>Highest boss level.</summary>
    public int MaxLevel { get; init; }

    /// <summary>Players past this add no health.</summary>
    public int MaxScaledPlayers { get; init; }

    /// <summary>Blows of the second way to qualify.</summary>
    public int QualifyHits { get; init; }

    /// <summary>Seconds near of the second way to qualify.</summary>
    public int QualifyNearSeconds { get; init; }

    /// <summary>What counts as near.</summary>
    public int NearTiles { get; init; }

    /// <summary>How long an absent player may come back for the reward.</summary>
    public int OfflineClaimSeconds { get; init; }

    /// <summary>How long the result stays on screen.</summary>
    public int ResultSeconds { get; init; }

    /// <summary>Boss health over its lair health.</summary>
    public float HealthMultiplier { get; init; }

    /// <summary>Boss health over its lair health in a singleplayer world, where one fights it alone.</summary>
    public float AloneHealthMultiplier { get; init; }

    /// <summary>Warning before a boss called with a horn appears.</summary>
    public int CalledAnnounceSeconds { get; init; }

    /// <summary>No horn calls a boss this close before a scheduled one.</summary>
    public int CallHoldBackSeconds { get; init; }

    /// <summary>Health added per participant after the first, as a share of the health for one.</summary>
    public float HealthPerExtraPlayer { get; init; }

    /// <summary>Share of maximum health that qualifies.</summary>
    public float QualifyDamageFraction { get; init; }

    /// <summary>Hours of hunting a reward is worth.</summary>
    public float RewardHuntingHours { get; init; }

    /// <summary>Share of the reward paid in material.</summary>
    public float MaterialShare { get; init; }

    /// <summary>Chance of the species material.</summary>
    public float BossMaterialChance { get; init; }

    /// <summary>Chance of the species' signature piece.</summary>
    public float SignatureChance { get; init; }

    /// <summary>Bosses that can appear; at least three.</summary>
    [JsonInclude]
    public IReadOnlyList<WorldBossSpecies> Species { get; internal set; } = [];

    /// <summary>Materials by player stage, ascending.</summary>
    [JsonInclude]
    public IReadOnlyList<WorldBossMaterialBand> Materials { get; internal set; } = [];
}
