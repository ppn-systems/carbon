// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Definitions;

namespace Carbon.Items.Enchanting;

/// <summary>One compiled enchant from <c>enchantments.json</c> (ADR-052).</summary>
public sealed class EnchantDefinition
{
    private readonly EnchantFit _fit;
    private readonly EnchantPower _power;
    private readonly byte[] _incompatible;

    internal EnchantDefinition(
        byte id,
        string code,
        EnchantCategory category,
        EnchantFit fit,
        EnchantPower power,
        int weight,
        byte[] incompatible)
    {
        this.Id = id;
        this.Code = code;
        this.Category = category;
        _fit = fit;
        _power = power;
        this.Weight = weight;
        _incompatible = incompatible;
    }

    /// <summary>Gets the numeric id stored on items (<c>1..255</c>).</summary>
    public byte Id { get; }

    /// <summary>Gets the lower_snake code (also the localization key suffix).</summary>
    public string Code { get; }

    /// <summary>Gets the budget category.</summary>
    public EnchantCategory Category { get; }

    /// <summary>Gets the item kinds it may roll on.</summary>
    public EnchantTargets AppliesTo => _fit.AppliesTo;

    /// <summary>Gets the equipment slots it is limited to (empty = any slot of <see cref="AppliesTo"/>).</summary>
    public ReadOnlyMemory<EquipmentSlotKind> Slots => _fit.Slots;

    /// <summary>Gets a value indicating whether it only rolls on bows and staffs.</summary>
    public bool RangedOnly => _fit.RangedOnly;

    /// <summary>Gets the hook it feeds.</summary>
    public EnchantEffect Effect => _power.Effect;

    /// <summary>Gets the highest rank (<c>1..5</c>).</summary>
    public byte MaxRank => _power.MaxRank;

    /// <summary>Gets the budget cost of one unit of value.</summary>
    public float BudgetScale => _power.BudgetScale;

    /// <summary>Gets the roll weight.</summary>
    public int Weight { get; }

    /// <summary>Gets the lowest item tier it may roll on.</summary>
    public int MinItemTier => _fit.MinItemTier;

    /// <summary>Gets the effect value at <paramref name="rank"/> (clamped to <c>1..MaxRank</c>).</summary>
    /// <param name="rank">Rank.</param>
    /// <returns>The value.</returns>
    public float ValueAt(byte rank) => _power.ValueAt(rank);

    /// <summary>Gets the budget an <paramref name="rank"/> line costs.</summary>
    /// <param name="rank">Rank.</param>
    /// <returns>The budget points.</returns>
    public float BudgetAt(byte rank) => _power.BudgetAt(rank);

    /// <summary>Gets whether this enchant may not share an item with <paramref name="enchantId"/>.</summary>
    /// <param name="enchantId">Other enchant id.</param>
    /// <returns><see langword="true"/> when incompatible.</returns>
    public bool IsIncompatibleWith(byte enchantId) => Array.IndexOf(_incompatible, enchantId) >= 0;

    /// <summary>Gets whether <paramref name="item"/>, enchantable as <paramref name="kind"/>, of <paramref name="itemTier"/> is where it may roll.</summary>
    internal bool AllowsOn(ItemArchetype item, EnchantTargets kind, int itemTier) => _fit.Allows(item, kind, itemTier);

    internal void SetIncompatible(int index, byte id) => _incompatible[index] = id;
}
