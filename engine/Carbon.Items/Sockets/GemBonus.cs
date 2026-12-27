// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;

namespace Carbon.Items.Sockets;

/// <summary>The summed gem values of everything a player wields and wears, one total per <see cref="GemStat"/>, in percent.</summary>
public struct GemBonus
{
    private const int Capacity = (int)GemStat.FrostWardPercent + 1;

    private Values _values;

    /// <summary>Gets the total of <paramref name="stat"/>.</summary>
    /// <param name="stat">Stat.</param>
    public readonly float this[GemStat stat] => (uint)stat < Capacity ? _values[(int)stat] : 0f;

    /// <summary>Adds <paramref name="value"/> to <paramref name="stat"/>.</summary>
    /// <param name="stat">Stat.</param>
    /// <param name="value">Percent.</param>
    public void Add(GemStat stat, float value)
    {
        if ((uint)stat < Capacity)
        {
            _values[(int)stat] += value;
        }
    }

    [InlineArray(Capacity)]
    private struct Values
    {
        private float _element0;
    }
}
