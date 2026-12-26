// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Progression.Config;

namespace Carbon.Progression.Characters;

/// <summary>
/// The Power (SM) each monster stage stands for, and the stage a hero's Power is equal to (ADR-080). Built once from the
/// experience curve of <c>progression.json</c>; evaluation allocates nothing.
/// </summary>
public sealed class PowerStageCurve
{
    private const double GrowthAboveMaxLevel = 1.045;

    private readonly int _maxLevel;
    private readonly ulong[] _cumulativeStagePower;

    /// <summary>Builds the table of stages <c>1..<paramref name="maxLevel"/></c> from the validated anchors of the curve.</summary>
    public PowerStageCurve(IReadOnlyList<XpAnchor> anchors, int maxLevel)
    {
        ArgumentNullException.ThrowIfNull(anchors);
        _maxLevel = maxLevel;
        uint[] xp = new uint[maxLevel + 1];
        int seg = 0;
        for (int lv = 1; lv < maxLevel; lv++)
        {
            while (seg + 1 < anchors.Count && anchors[seg + 1].Level <= lv)
            {
                seg++;
            }

            XpAnchor a = anchors[seg];
            if (seg + 1 >= anchors.Count || lv == a.Level)
            {
                xp[lv] = (uint)a.Xp;
                continue;
            }

            // Geometric interpolation keeps the growth rate smooth between anchors and the curve strictly monotonic.
            XpAnchor next = anchors[seg + 1];
            double t = (double)(lv - a.Level) / (next.Level - a.Level);
            double value = Math.Exp(Math.Log(a.Xp) + ((Math.Log(next.Xp) - Math.Log(a.Xp)) * t));
            xp[lv] = (uint)Math.Round(value);
        }

        ulong[] stagePower = new ulong[maxLevel + 1];
        stagePower[1] = 100UL;
        for (int lv = 2; lv <= maxLevel; lv++)
        {
            stagePower[lv] = stagePower[lv - 1] + xp[lv - 1];
        }

        _cumulativeStagePower = stagePower;
    }

    /// <summary>Returns the cumulative combat Power (SM) threshold corresponding to monster <paramref name="stage"/> (<c>1..65535</c>).</summary>
    public ulong GetStagePowerThreshold(int stage)
    {
        if (stage <= 1)
        {
            return 100UL;
        }

        if (stage <= _maxLevel)
        {
            return _cumulativeStagePower[stage];
        }

        double baseMax = _cumulativeStagePower[_maxLevel];
        double scaled = baseMax * Math.Pow(GrowthAboveMaxLevel, stage - _maxLevel);
        return scaled >= ulong.MaxValue ? ulong.MaxValue : (ulong)Math.Round(scaled);
    }

    /// <summary>Maps cumulative combat <paramref name="power"/> (SM) to an equivalent monster stage for anti-farm and loot scaling (ADR-080).</summary>
    public int GetEquivalentStage(ulong power)
    {
        if (power <= _cumulativeStagePower[1])
        {
            return 1;
        }

        ulong capPower = _cumulativeStagePower[_maxLevel];
        if (power <= capPower)
        {
            int idx = Array.BinarySearch(_cumulativeStagePower, 1, _maxLevel, power);
            return idx >= 0 ? idx : Math.Clamp((~idx) - 1, 1, _maxLevel);
        }

        double ratio = power / (double)capPower;
        double extra = Math.Log(ratio) / Math.Log(GrowthAboveMaxLevel);
        return Math.Clamp(_maxLevel + (int)Math.Floor(extra), _maxLevel, ushort.MaxValue);
    }
}
