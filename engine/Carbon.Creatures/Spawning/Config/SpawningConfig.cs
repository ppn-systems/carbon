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
    /// <summary>Gets the schema version.</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Gets the radius around the world origin (player spawn) where monsters never spawn.</summary>
    public float SafeZoneRadius { get; set; }

    /// <summary>Gets the extra tile margin kept clear of monsters around generated villages and shrines.</summary>
    public int VillageSafeMarginTiles { get; set; } = 20;

    /// <summary>Gets the safe tile radius kept clear of monsters around intact campfires.</summary>
    public int CampfireSafeMarginTiles { get; set; } = 10;

    /// <summary>Gets the spawn / AoI density cell size in world units.</summary>
    public float CellSize { get; set; } = 512f;

    /// <summary>Gets the radius, in cells, around each spawn anchor that the spawner keeps populated.</summary>
    public int ActivationRadiusCells { get; set; } = 2;

    /// <summary>Gets the minimum distance from any anchor at which a monster may appear.</summary>
    public float MinSpawnDistanceFromAnchor { get; set; }

    /// <summary>Gets the maximum distance from any anchor within which normal monsters may spawn (0 = unlimited inside active cells).</summary>
    public float MaxSpawnDistanceFromAnchor { get; set; } = 1800f;

    /// <summary>Gets the distance from all anchors beyond which idle normal monsters begin despawning (0 = disabled).</summary>
    public float DespawnDistanceFromAnchor { get; set; } = 2400f;

    /// <summary>Gets how many ticks an unengaged monster must remain beyond <see cref="DespawnDistanceFromAnchor"/> before despawning.</summary>
    public uint DespawnIdleTicks { get; set; } = 600;

    /// <summary>Gets the probability (<c>[0, 1]</c>) that a pack-enabled monster spawns additional packmates nearby.</summary>
    public float PackSpawnChance { get; set; } = 0.35f;

    /// <summary>Gets the maximum number of extra packmates spawned alongside a pack leader.</summary>
    public int MaxPackExtra { get; set; } = 2;

    /// <summary>Gets the minimum offset distance of a packmate from the pack leader.</summary>
    public float PackMinRadius { get; set; } = 44f;

    /// <summary>Gets the maximum offset distance of a packmate from the pack leader.</summary>
    public float PackMaxRadius { get; set; } = 104f;

    /// <summary>
    /// Gets how many candidate positions a cell samples per spawn opportunity before giving up until its next
    /// interval (rejections: safe zone, anchor distance, blocked tile, no monster eligible at the level).
    /// </summary>
    public int PlacementAttempts { get; set; } = 6;

    /// <summary>Gets the daytime maximum number of live spawned monsters per cell.</summary>
    public int BaseCellCap { get; set; } = 3;

    /// <summary>Gets the minimum ticks between two spawn attempts in the same cell.</summary>
    public uint SpawnIntervalTicks { get; set; } = 100;

    /// <summary>Gets the ticks a cell waits after one of its monsters dies before it may spawn again.</summary>
    public uint RespawnDelayTicks { get; set; } = 600;

    /// <summary>Gets how often (in ticks) the spawner evaluates cells.</summary>
    public uint ScanIntervalTicks { get; set; } = 10;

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
        copy.BaseCellCap = 0;
        copy.BossLairs = null;
        copy.LandBossLairs = [];
        copy.CavernBossLairs = null;
        return copy;
    }

    /// <summary>
    /// Returns a shallow copy tuned for subterranean cavern dungeons: slower random spawns, slower kill respawns,
    /// lower cell density, no surface night/Blood Moon surges, and no surface boss lairs (keeps <see cref="CavernBossLairs"/>; ADR-076).
    /// </summary>
    public SpawningConfig ForDungeon()
    {
        DungeonSpawningConfig d = this.Dungeon ?? new DungeonSpawningConfig();
        SpawningConfig copy = (SpawningConfig)this.MemberwiseClone();
        copy.SafeZoneRadius = 0f;
        copy.BaseCellCap = d.BaseCellCap;
        copy.SpawnIntervalTicks = d.SpawnIntervalTicks;
        copy.RespawnDelayTicks = d.RespawnDelayTicks;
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
        if (this.SafeZoneRadius < 0f || this.VillageSafeMarginTiles < 0 || this.CampfireSafeMarginTiles < 0 ||
            this.CellSize <= 0f || this.ActivationRadiusCells < 0 || this.BaseCellCap < 0 || this.PlacementAttempts < 1 ||
            this.MaxSpawnDistanceFromAnchor < 0f || this.DespawnDistanceFromAnchor < 0f ||
            this.MaxPackExtra < 0 || this.PackMinRadius < 0f || this.PackMaxRadius < this.PackMinRadius)
        {
            throw new ArgumentException("Spawner safe zone, cell size, activation radius, and cap must be non-negative; placement attempts must be positive.");
        }

        if (!IsProbability(this.PackSpawnChance))
        {
            throw new ArgumentException("PackSpawnChance must lie in [0, 1].");
        }

        if (this.MaxSpawnDistanceFromAnchor > 0f && this.MaxSpawnDistanceFromAnchor <= this.MinSpawnDistanceFromAnchor)
        {
            throw new ArgumentException("MaxSpawnDistanceFromAnchor must exceed MinSpawnDistanceFromAnchor when enabled.");
        }

        if (this.DespawnDistanceFromAnchor > 0f && this.MaxSpawnDistanceFromAnchor > 0f && this.DespawnDistanceFromAnchor < this.MaxSpawnDistanceFromAnchor)
        {
            throw new ArgumentException("DespawnDistanceFromAnchor must be >= MaxSpawnDistanceFromAnchor when both are enabled.");
        }

        if (this.ScanIntervalTicks == 0 || this.SpawnIntervalTicks == 0)
        {
            throw new ArgumentException("Spawner scan and spawn intervals must be positive.");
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
            (dungeon.ExitSafeMarginTiles < 0 || dungeon.BaseCellCap < 0 || dungeon.SpawnIntervalTicks == 0 ||
             dungeon.RespawnDelayTicks == 0 || !IsProbability(dungeon.PackSpawnChance) || dungeon.MaxPackExtra < 0))
        {
            throw new ArgumentException("Dungeon spawning overrides must be non-negative with positive spawnIntervalTicks and respawnDelayTicks, and valid packSpawnChance.");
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
