// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Simulation.ECS;

namespace Carbon.Combat.Stats;

/// <summary>
/// Dirty-cached stat aggregator recomputing <c>(Base + Flat) * (1 + SumPercentAdd) * Prod(1 + PercentMult)</c>
/// from base values and tagged <see cref="StatModifier"/> entries without cumulative float drift.
/// </summary>
public sealed class StatSheet : IReusableAttachment
{
    private const int StatCount = (int)StatKind.CritMultiplier + 1;

    private readonly float[] _baseValues = new float[StatCount];
    private readonly float[] _cachedValues = new float[StatCount];
    private readonly List<StatModifier> _modifiers = new(16);
    private ulong _dirtyMask = ulong.MaxValue;

    /// <inheritdoc/>
    public void ResetForReuse()
    {
        Array.Clear(_baseValues);
        Array.Clear(_cachedValues);
        _modifiers.Clear();
        _dirtyMask = ulong.MaxValue;
    }

    /// <summary>
    /// Sets the base value for <paramref name="stat"/> and marks it dirty for recomputation.
    /// </summary>
    /// <param name="stat">Target stat.</param>
    /// <param name="value">New base value.</param>
    public void SetBase(StatKind stat, float value)
    {
        int idx = ValidateIndex(stat);
        _baseValues[idx] = value;
        _dirtyMask |= 1UL << idx;
    }

    /// <summary>
    /// Gets the un-modified base value for <paramref name="stat"/>.
    /// </summary>
    /// <param name="stat">Target stat.</param>
    /// <returns>Base stat value.</returns>
    public float GetBase(StatKind stat) => _baseValues[ValidateIndex(stat)];

    /// <summary>
    /// Gets the effective aggregated value for <paramref name="stat"/>, recomputing if dirty.
    /// </summary>
    /// <param name="stat">Target stat.</param>
    /// <returns>Effective stat value.</returns>
    public float GetValue(StatKind stat)
    {
        int idx = ValidateIndex(stat);
        ulong bit = 1UL << idx;
        if ((_dirtyMask & bit) != 0UL)
        {
            _cachedValues[idx] = this.Recompute(stat, idx);
            _dirtyMask &= ~bit;
        }

        return _cachedValues[idx];
    }

    private float Recompute(StatKind stat, int idx)
    {
        float flat = 0f;
        float percentAdd = 0f;
        float percentMult = 1f;

        for (int i = 0; i < _modifiers.Count; i++)
        {
            StatModifier mod = _modifiers[i];
            if (mod.Stat != stat)
            {
                continue;
            }

            switch (mod.Kind)
            {
                case StatModifierKind.Flat:
                    flat += mod.Value;
                    break;
                case StatModifierKind.PercentAdd:
                    percentAdd += mod.Value;
                    break;
                case StatModifierKind.PercentMult:
                    percentMult *= MathF.Max(0f, 1f + mod.Value);
                    break;
                default:
                    break;
            }
        }

        return (_baseValues[idx] + flat) * MathF.Max(0f, 1f + percentAdd) * percentMult;
    }

    private static int ValidateIndex(StatKind stat)
    {
        int idx = (int)stat;
        if ((uint)idx >= StatCount)
        {
            throw new ArgumentOutOfRangeException(nameof(stat));
        }

        return idx;
    }
}
