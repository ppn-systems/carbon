// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;
using Carbon.Configuration.Modding.Scripting.Model;

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// Compile-time normalized and immutable condition predicate evaluated when a mod script rule triggers (ADR-069).
/// </summary>
internal readonly record struct CompiledScriptCondition
{
    private readonly int _minLevel;
    private readonly string? _worldId;
    private readonly bool? _isNight;
    private readonly bool? _isBloodMoon;
    private readonly string? _monsterId;
    private readonly float _chance;

    private CompiledScriptCondition(
        int minLevel,
        string? worldId,
        bool? isNight,
        bool? isBloodMoon,
        string? monsterId,
        float chance)
    {
        _minLevel = minLevel;
        _worldId = worldId;
        _isNight = isNight;
        _isBloodMoon = isBloodMoon;
        _monsterId = monsterId;
        _chance = chance;
    }

    public static CompiledScriptCondition Compile(ScriptCondition raw) =>
        new(
            minLevel: Math.Max(0, raw.MinLevel),
            worldId: string.IsNullOrWhiteSpace(raw.WorldId) ? null : raw.WorldId.Trim(),
            isNight: raw.IsNight,
            isBloodMoon: raw.IsBloodMoon,
            monsterId: string.IsNullOrWhiteSpace(raw.MonsterId) ? null : raw.MonsterId.Trim(),
            chance: float.IsFinite(raw.Chance) ? Math.Clamp(raw.Chance, 0f, 1f) : 1f);

    public bool Evaluate(in ScriptEvent args, ref DeterministicRandom rng)
    {
        if (_minLevel > 0 && args.PlayerLevel < _minLevel)
        {
            return false;
        }

        if (_worldId is not null && !string.Equals(_worldId, args.WorldId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (_isNight is bool reqNight && args.IsNight != reqNight)
        {
            return false;
        }

        if (_isBloodMoon is bool reqBlood && args.IsBloodMoon != reqBlood)
        {
            return false;
        }

        if (_monsterId is not null && !string.Equals(_monsterId, args.MonsterId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return _chance >= 1f || rng.NextFloat() < _chance;
    }
}
