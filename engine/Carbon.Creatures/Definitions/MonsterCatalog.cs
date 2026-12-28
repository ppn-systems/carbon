// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Combat.Attacks;

namespace Carbon.Creatures.Definitions;

/// <summary>
/// Immutable monster catalog, built by <see cref="MonsterCompiler"/>. Assigns each definition a stable <see cref="ushort"/> index (file order)
/// and flattens every attack into one contiguous <see cref="AttackProfile"/> table shared with <see cref="AttackSystem"/>.
/// </summary>
public sealed class MonsterCatalog
{
    private readonly MonsterDefinition[] _definitions;
    private readonly MonsterRow[] _rows;
    private readonly FrozenDictionary<string, ushort> _indexById;
    private readonly AttackProfile[] _profiles;
    private readonly AttackProfileDefinition[] _profileDefinitions;

    internal MonsterCatalog(
        MonsterDefinition[] definitions,
        MonsterRow[] rows,
        FrozenDictionary<string, ushort> indexById,
        AttackProfile[] profiles,
        AttackProfileDefinition[] profileDefinitions)
    {
        _definitions = definitions;
        _rows = rows;
        _indexById = indexById;
        _profiles = profiles;
        _profileDefinitions = profileDefinitions;
    }

    /// <summary>Gets a catalog with no monster, which a client holds until the server's one arrives.</summary>
    public static MonsterCatalog Empty { get; } = new([], [], FrozenDictionary<string, ushort>.Empty, [], []);

    /// <summary>Gets what every monster's health and damage are multiplied by at birth.</summary>
    public MonsterToughness Toughness { get; internal init; } = MonsterToughness.Plain;

    /// <summary>Gets the number of monster definitions.</summary>
    public int Count => _definitions.Length;

    /// <summary>Gets all definitions in index order.</summary>
    public ReadOnlySpan<MonsterDefinition> Definitions => _definitions;

    /// <summary>Gets the flattened attack profile table (pass to <see cref="AttackSystem"/>).</summary>
    public ReadOnlySpan<AttackProfile> AttackProfiles => _profiles;

    /// <summary>
    /// Gets the definition at <paramref name="monsterIndex"/>.
    /// </summary>
    /// <param name="monsterIndex">Monster index.</param>
    /// <returns>The definition.</returns>
    public MonsterDefinition GetDefinition(ushort monsterIndex) => _definitions[monsterIndex];

    /// <summary>
    /// Looks up the index of monster <paramref name="id"/>.
    /// </summary>
    /// <param name="id">Monster identifier.</param>
    /// <param name="monsterIndex">Resolved index.</param>
    /// <returns><see langword="true"/> if found.</returns>
    public bool TryGetIndex(string id, out ushort monsterIndex)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _indexById.TryGetValue(id, out monsterIndex);
    }

    /// <summary>
    /// Gets the index of monster <paramref name="id"/>.
    /// </summary>
    /// <param name="id">Monster identifier.</param>
    /// <returns>The monster index.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when the monster is unknown.</exception>
    public ushort GetIndex(string id) =>
        this.TryGetIndex(id, out ushort index) ? index : throw new KeyNotFoundException($"Unknown monster '{id}'.");

    /// <summary>
    /// Gets the contiguous attack profile id range of a monster (priority order).
    /// </summary>
    /// <param name="monsterIndex">Monster index.</param>
    /// <param name="firstProfileId">First profile id.</param>
    /// <param name="count">Number of profiles.</param>
    public void GetAttackProfileRange(ushort monsterIndex, out ushort firstProfileId, out int count)
    {
        MonsterRow row = _rows[monsterIndex];
        firstProfileId = row.FirstProfile;
        count = row.ProfileCount;
    }

    /// <summary>Gets the source definition for compiled <paramref name="profileId"/>, when in bounds.</summary>
    public bool TryGetAttackProfileDefinition(ushort profileId, out AttackProfileDefinition? definition)
    {
        if (profileId < _profileDefinitions.Length)
        {
            definition = _profileDefinitions[profileId];
            return true;
        }

        definition = null;
        return false;
    }

    /// <summary>
    /// Gets the 1-based pack id of a monster (stable for a given file order); 0 when the monster is solitary.
    /// </summary>
    /// <param name="monsterIndex">Monster index.</param>
    /// <returns>The pack id.</returns>
    public ushort GetPackId(ushort monsterIndex) => _rows[monsterIndex].PackId;

    /// <summary>
    /// Gets the distance a ranged monster or caster tries to hold (the configured preferred range, or the midpoint of
    /// its retreat and engage ranges).
    /// </summary>
    /// <param name="monsterIndex">Monster index.</param>
    /// <returns>The preferred range in world units.</returns>
    public float GetPreferredRange(ushort monsterIndex)
    {
        MonsterDefinition def = _definitions[monsterIndex];
        return def.Behavior.PreferredRange > 0f ? def.Behavior.PreferredRange : (def.RetreatRange + def.EngageRange) * 0.5f;
    }

    /// <summary>
    /// Gets the elite variant index of a monster.
    /// </summary>
    /// <param name="monsterIndex">Monster index.</param>
    /// <param name="eliteIndex">Elite variant index.</param>
    /// <returns><see langword="true"/> if the monster has an elite variant.</returns>
    public bool TryGetEliteVariant(ushort monsterIndex, out ushort eliteIndex)
    {
        int idx = _rows[monsterIndex].EliteVariant;
        eliteIndex = idx < 0 ? (ushort)0 : (ushort)idx;
        return idx >= 0;
    }
}
