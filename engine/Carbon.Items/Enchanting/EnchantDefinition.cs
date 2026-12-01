// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Definitions;

namespace Carbon.Items.Enchanting;

/// <summary>One compiled enchant from <c>enchantments.json</c> (ADR-052).</summary>
public sealed class EnchantDefinition
{
    private readonly float[] _values;
    private readonly byte[] _incompatible;

    internal EnchantDefinition(
        byte id,
        string code,
        EnchantCategory category,
        EnchantTargets appliesTo,
        EquipmentSlotKind[] slots,
        bool rangedOnly,
        EnchantEffect effect,
        float[] values,
        float budgetScale,
        int weight,
        int minItemTier,
        byte[] incompatible)
    {
        this.Id = id;
        this.Code = code;
        this.Category = category;
        this.AppliesTo = appliesTo;
        this.Slots = slots;
        this.RangedOnly = rangedOnly;
        this.Effect = effect;
        _values = values;
        this.BudgetScale = budgetScale;
        this.Weight = weight;
        this.MinItemTier = minItemTier;
        _incompatible = incompatible;
    }

    /// <summary>Gets the numeric id stored on items (<c>1..255</c>).</summary>
    public byte Id { get; }

    /// <summary>Gets the lower_snake code (also the localization key suffix).</summary>
    public string Code { get; }

    /// <summary>Gets the budget category.</summary>
    public EnchantCategory Category { get; }

    /// <summary>Gets the item kinds it may roll on.</summary>
    public EnchantTargets AppliesTo { get; }

    /// <summary>Gets the equipment slots it is limited to (empty = any slot of <see cref="AppliesTo"/>).</summary>
    public ReadOnlyMemory<EquipmentSlotKind> Slots { get; }

    /// <summary>Gets a value indicating whether it only rolls on bows and staffs.</summary>
    public bool RangedOnly { get; }

    /// <summary>Gets the hook it feeds.</summary>
    public EnchantEffect Effect { get; }

    /// <summary>Gets the highest rank (<c>1..5</c>).</summary>
    public byte MaxRank => (byte)_values.Length;

    /// <summary>Gets the budget cost of one unit of value.</summary>
    public float BudgetScale { get; }

    /// <summary>Gets the roll weight.</summary>
    public int Weight { get; }

    /// <summary>Gets the lowest item tier it may roll on.</summary>
    public int MinItemTier { get; }

    /// <summary>Gets the per-rank values (index 0 = rank I).</summary>
    public ReadOnlySpan<float> Values => _values;

    /// <summary>Gets the effect value at <paramref name="rank"/> (clamped to <c>1..MaxRank</c>).</summary>
    /// <param name="rank">Rank.</param>
    /// <returns>The value.</returns>
    public float ValueAt(byte rank) => _values[Math.Clamp(rank, (byte)1, this.MaxRank) - 1];

    /// <summary>Gets the budget an <paramref name="rank"/> line costs.</summary>
    /// <param name="rank">Rank.</param>
    /// <returns>The budget points.</returns>
    public float BudgetAt(byte rank) => this.ValueAt(rank) * this.BudgetScale;

    /// <summary>Gets whether this enchant may not share an item with <paramref name="enchantId"/>.</summary>
    /// <param name="enchantId">Other enchant id.</param>
    /// <returns><see langword="true"/> when incompatible.</returns>
    public bool IsIncompatibleWith(byte enchantId) => Array.IndexOf(_incompatible, enchantId) >= 0;

    internal void SetIncompatible(int index, byte id) => _incompatible[index] = id;
}
