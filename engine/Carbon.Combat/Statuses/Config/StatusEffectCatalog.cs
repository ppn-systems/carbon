// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Combat.Statuses.Config;

/// <summary>
/// Validated status effect definitions, heavy-hit and wake-up rules and monster procs from
/// <c>resources/config/status_effects.json</c> (ADR-029 D1). Immutable; a hot reload builds a new catalog.
/// </summary>
public sealed class StatusEffectCatalog
{
    /// <summary>Config document name (ADR-014).</summary>
    public const string DocumentName = "status_effects";

    internal const string FileName = "status_effects.json";

    private readonly Dictionary<ushort, StatusEffectDefinition> _byId = [];
    private readonly Dictionary<string, StatusEffectDefinition> _byKey = new(StringComparer.Ordinal);
    private readonly StatusEffectDefinition?[] _derived = new StatusEffectDefinition?[5];
    private readonly List<MonsterProcEntry> _procs = [];

    internal StatusEffectCatalog(StatusEffectsDocument document)
    {
        this.Effects = document.Effects;
        foreach (StatusEffectDefinition def in document.Effects)
        {
            def.FreezeVisualMask();
            _byId.Add(def.Id, def);
            _byKey.Add(def.Key, def);
            if (def.Derived != StatusDerivation.None)
            {
                _derived[(int)def.Derived] = def;
            }
        }

        if (document.HeavyHit is { } heavy)
        {
            this.HeavyHitEffect = _byKey[heavy.Effect];
            this.HeavyHitMinDamageFraction = heavy.MinDamageFraction;
        }

        if (document.RestedOnWake is { } rested)
        {
            this.RestedEffect = _byKey[rested.Effect];
            this.RestedMinRestFraction = rested.MinRestFraction;
        }

        foreach (MonsterStatusProc proc in document.MonsterProcs)
        {
            _procs.Add(new MonsterProcEntry(proc.Monster, _byKey[proc.Effect], proc.Chance, proc.Level, proc.DurationSeconds, proc.MinDamageFraction));
        }

        this.ShrinePrayerSeconds = document.Shrines.PrayerSeconds;
        this.ShrineDailyLimit = document.Shrines.DailyLimit;

        this.ProcLevels = document.ProcLevelScaling ?? new ProcLevelScaling();
    }

    /// <summary>Gets a catalog with no effects (nothing is ever applied).</summary>
    public static StatusEffectCatalog Empty { get; } = new(new StatusEffectsDocument { SchemaVersion = 1 });

    /// <summary>Gets how long a prayer at a shrine takes, in seconds.</summary>
    public float ShrinePrayerSeconds { get; }

    /// <summary>Gets how many shrines a character may use in one UTC day.</summary>
    public int ShrineDailyLimit { get; }

    /// <summary>Gets every definition in document order.</summary>
    public IReadOnlyList<StatusEffectDefinition> Effects { get; }

    /// <summary>Gets the effect a heavy hit applies, or <see langword="null"/>.</summary>
    public StatusEffectDefinition? HeavyHitEffect { get; }

    /// <summary>Gets the minimum mitigated damage, as a fraction of max HP, that counts as a heavy hit.</summary>
    public float HeavyHitMinDamageFraction { get; } = 1f;

    /// <summary>Gets the buff granted on waking well rested, or <see langword="null"/>.</summary>
    public StatusEffectDefinition? RestedEffect { get; }

    /// <summary>Gets the minimum rest fraction at wake-up for <see cref="RestedEffect"/>.</summary>
    public float RestedMinRestFraction { get; } = 1f;

    /// <summary>Gets how a monster's level and the night raise the level of its procs (ADR-036 D8).</summary>
    public ProcLevelScaling ProcLevels { get; }

    /// <summary>Gets every monster proc in document order.</summary>
    public IReadOnlyList<MonsterProcEntry> MonsterProcs => _procs;

    /// <summary>Gets a definition by wire id.</summary>
    /// <param name="id">Wire id.</param>
    /// <param name="definition">The definition when found.</param>
    /// <returns><see langword="true"/> when the id exists.</returns>
    public bool TryGet(uint id, out StatusEffectDefinition definition)
    {
        if (id <= ushort.MaxValue && _byId.TryGetValue((ushort)id, out StatusEffectDefinition? found))
        {
            definition = found;
            return true;
        }

        definition = null!;
        return false;
    }

    /// <summary>Gets a definition by key.</summary>
    /// <param name="key">Effect key.</param>
    /// <param name="definition">The definition when found.</param>
    /// <returns><see langword="true"/> when the key exists.</returns>
    public bool TryGetByKey(string key, out StatusEffectDefinition definition)
    {
        if (_byKey.TryGetValue(key, out StatusEffectDefinition? found))
        {
            definition = found;
            return true;
        }

        definition = null!;
        return false;
    }

    /// <summary>Gets the derived definition mirroring <paramref name="derivation"/>, or <see langword="null"/>.</summary>
    /// <param name="derivation">Needs condition.</param>
    /// <returns>The definition, or <see langword="null"/> when none is configured.</returns>
    public StatusEffectDefinition? GetDerived(StatusDerivation derivation) =>
        derivation is > StatusDerivation.None and <= StatusDerivation.WellFed ? _derived[(int)derivation] : null;
}
