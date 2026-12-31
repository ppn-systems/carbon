// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Items.Enchanting;

/// <summary>What an enchant does: the hook it feeds, its value at each rank and what a unit of value costs of the budget.</summary>
internal sealed class EnchantPower
{
    private readonly float[] _values;

    /// <summary>Initializes a new instance of the <see cref="EnchantPower"/> class.</summary>
    public EnchantPower(EnchantEffect effect, float[] values, float budgetScale)
    {
        this.Effect = effect;
        _values = values;
        this.BudgetScale = budgetScale;
    }

    /// <summary>Gets the hook it feeds.</summary>
    public EnchantEffect Effect { get; }

    /// <summary>Gets the highest rank.</summary>
    public byte MaxRank => (byte)_values.Length;

    /// <summary>Gets the budget cost of one unit of value.</summary>
    public float BudgetScale { get; }

    /// <summary>Gets the value at <paramref name="rank"/> (clamped to <c>1..MaxRank</c>).</summary>
    public float ValueAt(byte rank) => _values[Math.Clamp(rank, (byte)1, this.MaxRank) - 1];

    /// <summary>Gets the budget a line of <paramref name="rank"/> costs.</summary>
    public float BudgetAt(byte rank) => this.ValueAt(rank) * this.BudgetScale;
}
