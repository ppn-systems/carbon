// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Serialization;
using Carbon.Maps.Hydrology;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// Root model of <c>resources/config/spawning.json</c>: distance-based level curve, per-level stat curves,
/// night empowerment, spawner density / timer settings, and biome spawn tables.
/// </summary>
public sealed class SpawningConfig
{
    /// <summary>How far on each axis the shipped server sends entities to a player, exit margin included.</summary>
    public const float SentHalfExtent = 832f;

    /// <summary>Gets the schema version.</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Gets the radius around the world origin (player spawn) where monsters never spawn.</summary>
    public float SafeZoneRadius { get; set; }

    /// <summary>Gets the extra tile margin kept clear of monsters around generated villages and shrines.</summary>
    public int VillageSafeMarginTiles { get; set; } = 20;

    /// <summary>
    /// Gets how many monsters a lone player has within <see cref="SpawnRadius"/> by day (ADR-118 D1). <c>0</c> means no
    /// wandering monsters at all: the spawner places none by itself.
    /// </summary>
    public int PlayerBudget { get; set; } = 70;

    /// <summary>Gets the share of a budget each further player in the same area adds.</summary>
    public float GroupBudgetShare { get; set; } = 0.5f;

    /// <summary>Gets the most a group may multiply the budget by.</summary>
    public float GroupBudgetMaxMultiplier { get; set; } = 3f;

    /// <summary>
    /// Gets how many wandering monsters all players of a world share (ADR-118 D9). When their budgets ask for more,
    /// every budget is scaled by the same factor. <c>0</c> means no total.
    /// </summary>
    public int WorldBudget { get; set; } = 3000;

    /// <summary>
    /// Gets the radius around a player in which monsters spawn and count for their budget, and in which another player
    /// counts as being in the same area.
    /// </summary>
    public float SpawnRadius { get; set; } = 1792f;

    /// <summary>Gets how near a monster may appear on the first fill after a player enters a world.</summary>
    public float FirstFillMinDistance { get; set; } = 384f;

    /// <summary>Gets the ticks in which an empty area fills to half its budget; the fill slows as the area fills.</summary>
    public uint FillHalfTicks { get; set; } = 300;

    /// <summary>Gets how many killed monsters a minute are replaced for one player who stays on one spot.</summary>
    public float RefillPerMinute { get; set; } = 25f;

    /// <summary>Gets how many kills on one spot are replaced at the fill pace before <see cref="RefillPerMinute"/> caps it.</summary>
    public int RefillBurst { get; set; } = 20;

    /// <summary>Gets the distance from every player beyond which an idle monster leaves at random.</summary>
    public float DespawnNearDistance { get; set; } = 1792f;

    /// <summary>Gets the distance from every player beyond which an idle monster leaves at once.</summary>
    public float DespawnFarDistance { get; set; } = 2400f;

    /// <summary>Gets the mean ticks an idle monster between the two distances stays.</summary>
    public uint DespawnMeanTicks { get; set; } = 900;

    /// <summary>Gets the ticks a damaged monster stays, however far the players are.</summary>
    public uint DespawnHurtGraceTicks { get; set; } = 600;

    /// <summary>Gets the probability (<c>[0, 1]</c>) that a pack-enabled monster spawns additional packmates nearby.</summary>
    public float PackSpawnChance { get; set; } = 0.35f;

    /// <summary>Gets the maximum number of extra packmates spawned alongside a pack leader.</summary>
    public int MaxPackExtra { get; set; } = 2;

    /// <summary>Gets the minimum offset distance of a packmate from the pack leader.</summary>
    public float PackMinRadius { get; set; } = 44f;

    /// <summary>Gets the maximum offset distance of a packmate from the pack leader.</summary>
    public float PackMaxRadius { get; set; } = 104f;

    /// <summary>
    /// Gets how many positions are tried for each monster wanted (rejections: safe zone, a player's view, light, blocked
    /// tile, no monster eligible at the level).
    /// </summary>
    public int PlacementAttempts { get; set; } = 6;

    /// <summary>Gets how often (in ticks) the spawner looks at the players and their monsters.</summary>
    public uint ScanIntervalTicks { get; set; } = 15;

    /// <summary>Gets the collider layer assigned to spawned monsters.</summary>
    public uint MonsterLayer { get; set; } = 4;

    /// <summary>Gets the collider layer mask monsters target.</summary>
    public uint TargetLayerMask { get; set; } = 2;

    /// <summary>Gets the daytime chance that a spawn is upgraded to its elite variant.</summary>
    public float DayEliteChance { get; set; }

    /// <summary>Gets the distance-to-level curve.</summary>
    public LevelCurveConfig Level { get; set; } = new();

    /// <summary>Gets the per-level stat curves.</summary>
    public StatCurvesConfig StatCurves { get; set; } = new();

    /// <summary>Gets the night empowerment settings.</summary>
    public NightConfig Night { get; set; } = new();

    /// <summary>Gets the Blood Moon event settings (ADR-068).</summary>
    public BloodMoonConfig BloodMoon { get; set; } = new();

    /// <summary>Gets the rank table, rank rolls and champion affixes.</summary>
    public MonsterRanksConfig Ranks { get; set; } = new();

    /// <summary>Gets the biome spawn tables.</summary>
    public IReadOnlyList<SpawnTable> SpawnTables { get; set; } = [];

    /// <summary>Gets the spawn tables of water depth tiers (ADR-032 D14); water without a table spawns nothing.</summary>
    public IReadOnlyList<WaterSpawnTable> WaterSpawnTables { get; set; } = [];

    /// <summary>Gets the abyss boss and its lairs (ADR-032 D15), or <see langword="null"/> for a world without one.</summary>
    public BossLairConfig? BossLairs { get; set; }

    /// <summary>Gets optional land-biome boss lair configurations (ADR-048).</summary>
    public IReadOnlyList<BossLairConfig> LandBossLairs { get; set; } = [];

    /// <summary>Gets optional subterranean cavern boss lair configuration (ADR-077).</summary>
    public BossLairConfig? CavernBossLairs { get; set; }

    /// <summary>Gets optional dungeon-specific spawner overrides (ADR-076).</summary>
    public DungeonSpawningConfig? Dungeon { get; set; }

    /// <summary>Returns a shallow copy of this configuration with <see cref="SafeZoneRadius"/> overridden.</summary>
    /// <param name="safeZoneRadius">Non-negative safe zone radius around the world origin.</param>
    /// <returns>A new <see cref="SpawningConfig"/> instance with the requested safe zone radius.</returns>
    public SpawningConfig WithSafeZoneRadius(float safeZoneRadius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(safeZoneRadius);
        SpawningConfig copy = (SpawningConfig)this.MemberwiseClone();
        copy.SafeZoneRadius = safeZoneRadius;
        return copy;
    }

    /// <summary>Returns a shallow copy that spawns nothing by itself: the challenge tower places its own waves (ADR-095).</summary>
    public SpawningConfig ForArena()
    {
        SpawningConfig copy = (SpawningConfig)this.MemberwiseClone();
        copy.SafeZoneRadius = 0f;
        copy.PlayerBudget = 0;
        copy.BossLairs = null;
        copy.LandBossLairs = [];
        copy.CavernBossLairs = null;
        return copy;
    }

    /// <summary>
    /// Returns a shallow copy tuned for subterranean cavern dungeons: a smaller budget, a slower fill and refill, no surface night/Blood Moon surges, and no surface boss lairs (keeps <see cref="CavernBossLairs"/>; ADR-076).
    /// </summary>
    public SpawningConfig ForDungeon()
    {
        DungeonSpawningConfig d = this.Dungeon ?? new DungeonSpawningConfig();
        SpawningConfig copy = (SpawningConfig)this.MemberwiseClone();
        copy.SafeZoneRadius = 0f;
        copy.PlayerBudget = d.PlayerBudget;
        copy.FillHalfTicks = d.FillHalfTicks;
        copy.RefillPerMinute = d.RefillPerMinute;
        copy.RefillBurst = d.RefillBurst;
        copy.PackSpawnChance = d.PackSpawnChance;
        copy.MaxPackExtra = d.MaxPackExtra;
        copy.Night = new NightConfig
        {
            StartHour = this.Night.StartHour,
            EndHour = this.Night.EndHour,
            StatMultiplier = 1f,
            DensityMultiplier = 1f,
            EliteChance = this.DayEliteChance,
        };
        copy.BossLairs = null;
        copy.LandBossLairs = [];
        return copy;
    }

    /// <summary>
    /// Parses and validates a <c>spawning.json</c> document.
    /// </summary>
    /// <param name="json">JSON document text.</param>
    /// <returns>The validated configuration.</returns>
    /// <exception cref="JsonException">Thrown for malformed JSON, unknown members, or invalid enum names.</exception>
    public static SpawningConfig FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        SpawningConfig config = JsonSerializer.Deserialize(json, CreaturesJsonContext.Default.SpawningConfig)
            ?? throw new JsonException("spawning.json is empty.");
        config.Validate();
        return config;
    }

    /// <summary>
    /// Validates internal consistency (contiguous monotonic bands, probabilities, positive timers).
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when a value is inconsistent.</exception>
    public void Validate()
    {
        if (this.SafeZoneRadius < 0f || this.VillageSafeMarginTiles < 0 || this.PlacementAttempts < 1 ||
            this.MaxPackExtra < 0 || this.PackMinRadius < 0f || this.PackMaxRadius < this.PackMinRadius)
        {
            throw new ArgumentException("Spawner safe zone, village margin and pack values must be non-negative; placement attempts must be positive.");
        }

        if (this.PlayerBudget < 0 || this.WorldBudget < 0 || this.GroupBudgetShare < 0f || this.GroupBudgetMaxMultiplier < 1f ||
            this.FirstFillMinDistance < 0f || this.SpawnRadius <= this.FirstFillMinDistance ||
            this.FillHalfTicks == 0 || this.RefillPerMinute < 0f || this.RefillBurst < 1)
        {
            throw new ArgumentException(
                "Spawner budget needs playerBudget >= 0, worldBudget >= 0, groupBudgetShare >= 0, groupBudgetMaxMultiplier >= 1, spawnRadius > " +
                "firstFillMinDistance >= 0, fillHalfTicks > 0, refillPerMinute >= 0 and refillBurst >= 1.");
        }

        if (this.DespawnNearDistance < 0f || this.DespawnFarDistance < this.DespawnNearDistance || this.DespawnMeanTicks == 0)
        {
            throw new ArgumentException("Spawner despawn distances need 0 <= despawnNearDistance <= despawnFarDistance and despawnMeanTicks > 0.");
        }

        if (this.SpawnRadius <= SentHalfExtent)
        {
            throw new ArgumentException($"spawnRadius must be beyond the {SentHalfExtent} a player is sent, or nothing could appear out of sight.");
        }

        if (this.DespawnFarDistance < this.SpawnRadius)
        {
            throw new ArgumentException("despawnFarDistance must be at least spawnRadius, or monsters would leave as fast as they appear.");
        }

        if (!IsProbability(this.PackSpawnChance))
        {
            throw new ArgumentException("PackSpawnChance must lie in [0, 1].");
        }

        if (this.ScanIntervalTicks == 0)
        {
            throw new ArgumentException("Spawner scan interval must be positive.");
        }

        if (!IsProbability(this.DayEliteChance) || !IsProbability(this.Night.EliteChance))
        {
            throw new ArgumentException("Elite chances must lie in [0, 1].");
        }

        if (this.Night.StatMultiplier < 1f || this.Night.DensityMultiplier < 1f)
        {
            throw new ArgumentException("Night stat and density multipliers must be >= 1 (night is never weaker).");
        }

        if (this.BloodMoon.MinDayNumber < 1 || this.BloodMoon.CooldownDays < 0 || this.BloodMoon.PityMaxDays < 1 ||
            !IsProbability(this.BloodMoon.FullMoonChance) || !IsProbability(this.BloodMoon.OtherMoonChance) ||
            !IsProbability(this.BloodMoon.EliteChance) ||
            this.BloodMoon.StatMultiplier < 1f || this.BloodMoon.MoveSpeedMultiplier < 1f ||
            this.BloodMoon.DensityMultiplier < 1f || this.BloodMoon.AggroMultiplierBonus < 1f ||
            this.BloodMoon.ExperienceMultiplier < 1f || this.BloodMoon.BonusLootRolls < 0)
        {
            throw new ArgumentException("BloodMoon configuration values must be non-negative, probabilities in [0, 1], and multipliers >= 1.");
        }

        IReadOnlyList<LevelBand> bands = this.Level.Bands;
        if (bands.Count == 0 || bands[0].StartDistance != 0f || this.Level.MaxLevel < 1 || this.Level.LevelsPerUnitBeyond < 0f)
        {
            throw new ArgumentException("Level curve needs at least one band starting at distance 0 and a positive max level.");
        }

        for (int i = 0; i < bands.Count; i++)
        {
            LevelBand band = bands[i];
            if (band.EndDistance <= band.StartDistance || band.EndLevel < band.StartLevel || band.StartLevel < 1f)
            {
                throw new ArgumentException($"Level band '{band.Name}' must have increasing distance and non-decreasing level >= 1.");
            }

            if (i > 0 && (band.StartDistance != bands[i - 1].EndDistance || band.StartLevel != bands[i - 1].EndLevel))
            {
                throw new ArgumentException($"Level band '{band.Name}' must start where '{bands[i - 1].Name}' ends (distance and level).");
            }
        }

        ValidateCurve(this.StatCurves.Hp, "hp");
        ValidateCurve(this.StatCurves.Damage, "damage");
        ValidateCurve(this.StatCurves.Armor, "armor");
        ValidateCurve(this.StatCurves.Speed, "speed");
        this.Ranks.Validate();

        for (int t = 0; t < this.SpawnTables.Count; t++)
        {
            SpawnTable table = this.SpawnTables[t];
            if (!Enum.IsDefined(table.Biome))
            {
                throw new ArgumentException($"Spawn table #{t} references unknown biome '{table.Biome}'.");
            }

            for (int e = 0; e < table.Entries.Count; e++)
            {
                SpawnTableEntry entry = table.Entries[e];
                if (string.IsNullOrWhiteSpace(entry.Monster) || entry.Weight < 0f || entry.NightWeight < 0f)
                {
                    throw new ArgumentException($"Spawn table '{table.Biome}' entry #{e} is invalid.");
                }
            }
        }

        for (int t = 0; t < this.WaterSpawnTables.Count; t++)
        {
            WaterSpawnTable table = this.WaterSpawnTables[t];
            if (table.Tier is < WaterDepthTier.Shore or > WaterDepthTier.Abyss)
            {
                throw new ArgumentException($"Water spawn table #{t} must name a water tier (Shore..Abyss), not '{table.Tier}'.");
            }

            for (int e = 0; e < table.Entries.Count; e++)
            {
                SpawnTableEntry entry = table.Entries[e];
                if (string.IsNullOrWhiteSpace(entry.Monster) || entry.Weight < 0f || entry.NightWeight < 0f)
                {
                    throw new ArgumentException($"Water spawn table '{table.Tier}' entry #{e} is invalid.");
                }
            }
        }

        if (this.BossLairs is { } lairs)
        {
            ValidateBossLair(lairs, "bossLairs");
        }

        for (int b = 0; b < this.LandBossLairs.Count; b++)
        {
            ValidateBossLair(this.LandBossLairs[b], $"landBossLairs[{b}]");
        }

        if (this.CavernBossLairs is { } cavernLairs)
        {
            ValidateBossLair(cavernLairs, "cavernBossLairs");
        }

        if (this.Dungeon is { } dungeon &&
            (dungeon.ExitSafeMarginTiles < 0 || dungeon.PlayerBudget < 0 || dungeon.FillHalfTicks == 0 ||
             dungeon.RefillPerMinute < 0f || dungeon.RefillBurst < 1 || !IsProbability(dungeon.PackSpawnChance) || dungeon.MaxPackExtra < 0))
        {
            throw new ArgumentException("Dungeon spawning overrides need a non-negative budget, margin and pack values, a positive fill time and burst.");
        }
    }

    private static void ValidateBossLair(BossLairConfig lairs, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(lairs.Monster) || !IsProbability(lairs.LairChance) || lairs.ActivationRadius <= 0f ||
            lairs.RespawnTicks == 0 || lairs.IdleDespawnTicks == 0)
        {
            throw new ArgumentException($"{fieldName} needs a monster, a lairChance in [0, 1], a positive activationRadius, respawnTicks and idleDespawnTicks.");
        }
    }

    private static bool IsProbability(float value) => value is >= 0f and <= 1f;

    private static void ValidateCurve(StatCurve curve, string name)
    {
        if (curve is null || curve.PerLevel < 0f || curve.Exponent <= 0f || curve.MaxMultiplier < 1f)
        {
            throw new ArgumentException($"Stat curve '{name}' must have perLevel >= 0, exponent > 0, maxMultiplier >= 1.");
        }
    }
}
