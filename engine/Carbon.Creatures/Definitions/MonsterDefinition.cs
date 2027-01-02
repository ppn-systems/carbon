// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Data.Abstractions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;

namespace Carbon.Creatures.Definitions;

/// <summary>
/// Static, data-driven monster definition loaded from <c>resources/config/monsters.json</c>.
/// The server never sends sprite data: clients resolve visuals from <see cref="VisualArchetype"/>.
/// </summary>
public sealed class MonsterDefinition : IDataDefinition<string>
{
    /// <summary>The <see cref="MaxLevel"/> from which a species has no upper end (ADR-080).</summary>
    public const int OpenEndedLevel = 100;

    /// <summary>Gets the unique snake_case monster identifier.</summary>
    [JsonInclude]
    public string Id { get; internal set; } = string.Empty;

    /// <summary>Gets the display name.</summary>
    [JsonInclude]
    public string DisplayName { get; internal set; } = string.Empty;

    /// <summary>
    /// Gets the protocol archetype id replicated in <c>EntityEnteredViewEvent</c>; clients resolve the vector rig from it
    /// (see <c>WorldActorCatalog</c>). Elite variants may share their base monster's archetype.
    /// </summary>
    public ushort ArchetypeId { get; init; }

    /// <summary>Gets the client visual archetype key used to pick sprites / animation sets.</summary>
    [JsonInclude]
    public string VisualArchetype { get; internal set; } = string.Empty;

    /// <summary>Gets the loot table identifier (by convention equal to <see cref="Id"/>).</summary>
    [JsonInclude]
    public string LootTableId { get; internal set; } = string.Empty;

    /// <summary>Gets a value indicating whether this definition is an elite variant.</summary>
    public bool IsElite { get; init; }

    /// <summary>
    /// Gets a value indicating whether this is a boss (ADR-032 D15): it rises only at its lair, never from a spawn
    /// table, and rolls loot with the boss multipliers.
    /// </summary>
    public bool IsBoss { get; init; }

    /// <summary>Gets the boss enrage multipliers (bosses only; the defaults apply when omitted).</summary>
    [JsonInclude]
    public BossEnrageConfig Enrage { get; internal set; } = new();

    /// <summary>Gets the optional identifier of the elite variant spawned on an elite roll.</summary>
    public string? EliteVariant { get; init; }

    /// <summary>Gets the collision radius.</summary>
    [JsonInclude]
    public float Radius { get; internal set; } = 8f;

    /// <summary>Gets the level-1 daytime base stats.</summary>
    [JsonInclude]
    public MonsterBaseStats Stats { get; internal set; } = new();

    /// <summary>Gets the target detection radius.</summary>
    public float AggroRange { get; init; }

    /// <summary>Gets the tether radius around the spawn point before leashing home.</summary>
    public float LeashRange { get; init; }

    /// <summary>Gets the distance at which the monster stops chasing and starts fighting.</summary>
    public float EngageRange { get; init; }

    /// <summary>Gets the distance below which the monster backs off (kiting); 0 for melee brawlers.</summary>
    public float RetreatRange { get; init; }

    /// <summary>Gets the idle patrol radius around the spawn point.</summary>
    public float PatrolRadius { get; init; }

    /// <summary>Gets the lowest level at which this monster spawns (aligned with its loot table band).</summary>
    [JsonInclude]
    public int MinLevel { get; internal set; } = 1;

    /// <summary>Gets the highest level at which this monster spawns.</summary>
    [JsonInclude]
    public int MaxLevel { get; internal set; } = OpenEndedLevel;

    /// <summary>Gets a value indicating whether the species stops appearing above <see cref="MaxLevel"/>.</summary>
    [JsonIgnore]
    public bool HasLevelCap => this.MaxLevel < OpenEndedLevel;

    /// <summary>Gets the biomes this monster naturally inhabits.</summary>
    [JsonInclude]
    public IReadOnlyList<BiomeKind> PreferredBiomes { get; internal set; } = [];

    /// <summary>
    /// Gets the depth tiers a water creature lives in (ADR-032 D14), or <see langword="null"/> for a land monster. A
    /// water creature spawns only from the water spawn tables of those tiers and never leaves them.
    /// </summary>
    public WaterHabitat? Habitat { get; init; }

    /// <summary>
    /// Gets a value indicating whether the species does not mind lava (ADR-227 D8): it walks in it and chooses its way
    /// through it. A water creature cannot.
    /// </summary>
    public bool WalksInLava { get; init; }

    /// <summary>Gets the tactical personality (positioning role, pack, flee, give-up, night aggression).</summary>
    [JsonInclude]
    public MonsterBehaviorDefinition Behavior { get; internal set; } = new();

    /// <summary>Gets the optional rare per-instance status proc trait rolled at spawn.</summary>
    public MonsterRareProcDefinition? RareProc { get; init; }

    /// <summary>Gets the attack profiles in priority order.</summary>
    [JsonInclude]
    public IReadOnlyList<AttackProfileDefinition> Attacks { get; internal set; } = [];

    /// <summary>Gets a value indicating whether the monster casts: one of its attacks is a spell.</summary>
    [JsonIgnore]
    public bool Casts
    {
        get
        {
            for (int i = 0; i < this.Attacks.Count; i++)
            {
                if (this.Attacks[i].Kind == AttackKind.Spell)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Whether a boss is enraged at <paramref name="healthFraction"/>: it moves faster and hits harder.</summary>
    /// <param name="healthFraction">Share of its health left.</param>
    public bool IsEnragedAt(float healthFraction) => this.IsBoss && healthFraction <= BossEnrage.HealthFraction;

    /// <summary>Determines whether this monster may spawn at <paramref name="level"/>.</summary>
    /// <param name="level">Spawn-point level from <c>MonsterScaling.EvaluateLevel</c>.</param>
    /// <returns><see langword="true"/> from <see cref="MinLevel"/> up to where the species ends.</returns>
    public bool IsSpawnableAt(int level) => level >= this.MinLevel && this.ReachesLevel(level);

    /// <summary>Determines whether the upper end of the species lies at or above <paramref name="level"/>.</summary>
    /// <param name="level">The level asked about.</param>
    /// <returns><see langword="true"/> for every level of a species without a cap, else up to <see cref="MaxLevel"/>.</returns>
    public bool ReachesLevel(int level) => !this.HasLevelCap || level <= this.MaxLevel;
}
