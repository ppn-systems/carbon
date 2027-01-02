// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Carbon.Creatures.Scaling;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// Root model of <c>resources/config/spawning.json</c>: distance-based level curve, per-level stat curves,
/// night empowerment, spawner density / timer settings, and biome spawn tables.
/// </summary>
public sealed record SpawningConfig
{
    /// <summary>How far on each axis the shipped server sends entities to a player, exit margin included.</summary>
    public const float SentHalfExtent = 832f;

    /// <summary>Gets the schema version.</summary>
    [JsonInclude]
    public int SchemaVersion { get; internal set; } = 1;

    /// <summary>Gets the radius around the world origin (player spawn) where monsters never spawn.</summary>
    public float SafeZoneRadius { get; init; }

    /// <summary>Gets the extra tile margin kept clear of monsters around generated villages and shrines.</summary>
    [JsonInclude]
    public int VillageSafeMarginTiles { get; internal set; } = 20;

    /// <summary>
    /// Gets how many monsters a lone player has within <see cref="SpawnRadius"/> by day (ADR-118 D1). <c>0</c> means no
    /// wandering monsters at all: the spawner places none by itself.
    /// </summary>
    [JsonInclude]
    public int PlayerBudget { get; internal set; } = 70;

    /// <summary>Gets the share of a budget each further player in the same area adds.</summary>
    [JsonInclude]
    public float GroupBudgetShare { get; internal set; } = 0.5f;

    /// <summary>Gets the most a group may multiply the budget by.</summary>
    [JsonInclude]
    public float GroupBudgetMaxMultiplier { get; internal set; } = 3f;

    /// <summary>
    /// Gets how many wandering monsters all players of a world share (ADR-118 D9). When their budgets ask for more,
    /// every budget is scaled by the same factor. <c>0</c> means no total.
    /// </summary>
    [JsonInclude]
    public int WorldBudget { get; internal set; } = 3000;

    /// <summary>
    /// Gets the radius around a player in which monsters spawn and count for their budget, and in which another player
    /// counts as being in the same area.
    /// </summary>
    [JsonInclude]
    public float SpawnRadius { get; internal set; } = 1792f;

    /// <summary>Gets how near a monster may appear on the first fill after a player enters a world.</summary>
    [JsonInclude]
    public float FirstFillMinDistance { get; internal set; } = 384f;

    /// <summary>Gets the ticks in which an empty area fills to half its budget; the fill slows as the area fills.</summary>
    [JsonInclude]
    public uint FillHalfTicks { get; internal set; } = 300;

    /// <summary>Gets how many killed monsters a minute are replaced for one player who stays on one spot.</summary>
    [JsonInclude]
    public float RefillPerMinute { get; internal set; } = 25f;

    /// <summary>Gets how many kills on one spot are replaced at the fill pace before <see cref="RefillPerMinute"/> caps it.</summary>
    [JsonInclude]
    public int RefillBurst { get; internal set; } = 20;

    /// <summary>Gets the distance from every player beyond which an idle monster leaves at random.</summary>
    [JsonInclude]
    public float DespawnNearDistance { get; internal set; } = 1792f;

    /// <summary>Gets the distance from every player beyond which an idle monster leaves at once.</summary>
    [JsonInclude]
    public float DespawnFarDistance { get; internal set; } = 2400f;

    /// <summary>Gets the mean ticks an idle monster between the two distances stays.</summary>
    [JsonInclude]
    public uint DespawnMeanTicks { get; internal set; } = 900;

    /// <summary>Gets the ticks a damaged monster stays, however far the players are.</summary>
    [JsonInclude]
    public uint DespawnHurtGraceTicks { get; internal set; } = 600;

    /// <summary>Gets the probability (<c>[0, 1]</c>) that a pack-enabled monster spawns additional packmates nearby.</summary>
    [JsonInclude]
    public float PackSpawnChance { get; internal set; } = 0.35f;

    /// <summary>Gets the maximum number of extra packmates spawned alongside a pack leader.</summary>
    [JsonInclude]
    public int MaxPackExtra { get; internal set; } = 2;

    /// <summary>Gets the minimum offset distance of a packmate from the pack leader.</summary>
    [JsonInclude]
    public float PackMinRadius { get; internal set; } = 44f;

    /// <summary>Gets the maximum offset distance of a packmate from the pack leader.</summary>
    [JsonInclude]
    public float PackMaxRadius { get; internal set; } = 104f;

    /// <summary>
    /// Gets how many positions are tried for each monster wanted (rejections: safe zone, a player's view, light, blocked
    /// tile, no monster eligible at the level).
    /// </summary>
    [JsonInclude]
    public int PlacementAttempts { get; internal set; } = 6;

    /// <summary>Gets how often (in ticks) the spawner looks at the players and their monsters.</summary>
    [JsonInclude]
    public uint ScanIntervalTicks { get; internal set; } = 15;

    /// <summary>Gets the collider layer assigned to spawned monsters.</summary>
    [JsonInclude]
    public uint MonsterLayer { get; internal set; } = 4;

    /// <summary>Gets the collider layer mask monsters target.</summary>
    [JsonInclude]
    public uint TargetLayerMask { get; internal set; } = 2;

    /// <summary>Gets the daytime chance that a spawn is upgraded to its elite variant.</summary>
    public float DayEliteChance { get; init; }

    /// <summary>Gets the distance-to-level curve.</summary>
    [JsonInclude]
    public LevelCurveConfig Level { get; internal set; } = new();

    /// <summary>Gets the per-level stat curves.</summary>
    [JsonInclude]
    public StatCurvesConfig StatCurves { get; internal set; } = new();

    /// <summary>Gets the night empowerment settings.</summary>
    [JsonInclude]
    public NightConfig Night { get; internal set; } = new();

    /// <summary>Gets the Blood Moon event settings (ADR-068).</summary>
    [JsonInclude]
    public BloodMoonConfig BloodMoon { get; internal set; } = new();

    /// <summary>Gets the pack a motherlode calls (ADR-194 D9).</summary>
    [JsonInclude]
    public MotherlodePackConfig MotherlodePack { get; internal set; } = new();

    /// <summary>Gets the rank table, rank rolls and champion affixes.</summary>
    [JsonInclude]
    public MonsterRanksConfig Ranks { get; internal set; } = new();

    /// <summary>Gets the biome spawn tables.</summary>
    [JsonInclude]
    public IReadOnlyList<SpawnTable> SpawnTables { get; internal set; } = [];

    /// <summary>Gets the spawn tables of water depth tiers (ADR-032 D14); water without a table spawns nothing.</summary>
    [JsonInclude]
    public IReadOnlyList<WaterSpawnTable> WaterSpawnTables { get; internal set; } = [];

    /// <summary>Gets the abyss boss and its lairs (ADR-032 D15), or <see langword="null"/> for a world without one.</summary>
    public BossLairConfig? BossLairs { get; init; }

    /// <summary>Gets optional land-biome boss lair configurations (ADR-048).</summary>
    [JsonInclude]
    public IReadOnlyList<BossLairConfig> LandBossLairs { get; internal set; } = [];

    /// <summary>Gets optional subterranean cavern boss lair configuration (ADR-077).</summary>
    public BossLairConfig? CavernBossLairs { get; init; }

    /// <summary>Gets optional dungeon-specific spawner overrides (ADR-076).</summary>
    public DungeonSpawningConfig? Dungeon { get; init; }

    /// <summary>Gets what holds in the land under the mines (ADR-227); without it nothing lives there.</summary>
    public UnderworldSpawningConfig? Underworld { get; init; }

    /// <summary>
    /// Gets how many levels this world adds to what its distance gives: zero, but in the copy of
    /// <see cref="ForUnderworld"/>.
    /// </summary>
    [JsonIgnore]
    public int LevelOffset { get; private init; }

    /// <summary>
    /// Gets what a kill in this world pays in experience for each one on the surface: one, but under the ground of the
    /// underworld.
    /// </summary>
    [JsonIgnore]
    public float ExperienceMultiplier { get; private init; } = 1f;

    /// <summary>Gets what lies in the lakes of lava of this world; nothing above the underworld.</summary>
    [JsonIgnore]
    public LavaLakeConfig? LavaLake { get; private init; }

    /// <summary>Gets whether a Blood Moon reaches the monsters of this world; not under the ground of the underworld.</summary>
    [JsonIgnore]
    public bool HasBloodMoon { get; private init; } = true;

    /// <summary>Returns a shallow copy of this configuration with <see cref="SafeZoneRadius"/> overridden.</summary>
    /// <param name="safeZoneRadius">Non-negative safe zone radius around the world origin.</param>
    /// <returns>A new <see cref="SpawningConfig"/> instance with the requested safe zone radius.</returns>
    public SpawningConfig WithSafeZoneRadius(float safeZoneRadius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(safeZoneRadius);
        return this with { SafeZoneRadius = safeZoneRadius };
    }

    /// <summary>Returns a shallow copy that spawns nothing by itself: the challenge tower places its own waves (ADR-095).</summary>
    public SpawningConfig ForArena() =>
        this with { SafeZoneRadius = 0f, PlayerBudget = 0, BossLairs = null, LandBossLairs = [], CavernBossLairs = null };

    /// <summary>
    /// Returns a shallow copy tuned for subterranean cavern dungeons: a smaller budget, a slower fill and refill, no surface night/Blood Moon surges, and no surface boss lairs (keeps <see cref="CavernBossLairs"/>; ADR-076).
    /// </summary>
    public SpawningConfig ForDungeon()
    {
        DungeonSpawningConfig d = this.Dungeon ?? new DungeonSpawningConfig();
        return this with
        {
            SafeZoneRadius = 0f,
            PlayerBudget = d.PlayerBudget,
            FillHalfTicks = d.FillHalfTicks,
            RefillPerMinute = d.RefillPerMinute,
            RefillBurst = d.RefillBurst,
            PackSpawnChance = d.PackSpawnChance,
            MaxPackExtra = d.MaxPackExtra,
            Night = this.Night with { StatMultiplier = 1f, DensityMultiplier = 1f, EliteChance = this.DayEliteChance },
            BossLairs = null,
            LandBossLairs = [],
        };
    }

    /// <summary>
    /// Returns a shallow copy for the land under the mines (ADR-227): its own numbers from
    /// <see cref="UnderworldSpawningConfig"/>, every level raised by <see cref="UnderworldSpawningConfig.LevelOffset"/>, no
    /// night and no Blood Moon. While <see cref="UnderworldSpawningConfig.Monsters"/> is off nothing at all lives there.
    /// </summary>
    public SpawningConfig ForUnderworld()
    {
        UnderworldSpawningConfig u = this.Underworld ?? new UnderworldSpawningConfig();
        DungeonSpawningConfig deep = (this.Dungeon ?? new DungeonSpawningConfig()) with
        {
            ExitSafeMarginTiles = u.ExitSafeMarginTiles,
            PlayerBudget = u.PlayerBudget,
            FillHalfTicks = u.FillHalfTicks,
            RefillPerMinute = u.RefillPerMinute,
            RefillBurst = u.RefillBurst,
            PackSpawnChance = u.PackSpawnChance,
            MaxPackExtra = u.MaxPackExtra,
        };
        SpawningConfig below = (this with { Dungeon = deep }).ForDungeon() with
        {
            LevelOffset = u.LevelOffset,
            ExperienceMultiplier = u.ExperienceMultiplier,
            HasBloodMoon = false,
            LavaLake = u.Lake,

            // Water species are chosen by water alone: the lakes below would fill with creatures of the sea.
            WaterSpawnTables = [],
            BloodMoon = this.BloodMoon with
            {
                StatMultiplier = 1f,
                MoveSpeedMultiplier = 1f,
                DensityMultiplier = 1f,
                EliteChance = this.DayEliteChance,
                AggroMultiplierBonus = 1f,
                BonusLootRolls = 0,
            },
        };
        return u.Monsters ? below : below.ForArena();
    }
}
