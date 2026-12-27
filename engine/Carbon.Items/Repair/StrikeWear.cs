// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Inventory;

namespace Carbon.Items.Repair;

/// <summary>How much durability one combat strike takes (ADR-081).</summary>
public sealed class StrikeWear
{
    private readonly float[] _weaponByTier;

    internal StrikeWear(float tool, float[] weaponByTier)
    {
        this.Tool = tool;
        _weaponByTier = weaponByTier;
    }

    /// <summary>Gets the per-strike wear of a non-weapon tool.</summary>
    public float Tool { get; }

    /// <summary>Gets the durability lost on one strike for <paramref name="category"/> at <paramref name="tier"/>.</summary>
    /// <param name="category">Item category.</param>
    /// <param name="tier">Item tier (<c>0..N</c>; clamped to the highest defined tier index).</param>
    /// <returns>Per-strike durability wear.</returns>
    public float Of(ItemCategory category, int tier) =>
        category != ItemCategory.Weapon ? this.Tool : _weaponByTier[Math.Clamp(tier, 0, _weaponByTier.Length - 1)];
}
