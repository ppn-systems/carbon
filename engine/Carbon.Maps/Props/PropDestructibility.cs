// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.InteropServices;

namespace Carbon.Maps.Props;

/// <summary>
/// Unmanaged value object defining the destructibility, health durability, and harvesting parameters
/// of an environmental prop or map structure.
/// Maintains DDD purity: encapsulates prop health and tier without coupling to inventory/crafting systems.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PropDestructibility(
    bool IsDestructible,
    float MaxDurability,
    float CurrentDurability,
    byte HarvestTier,
    bool IsDestroyed)
{
    /// <summary>
    /// Gets a value indicating an indestructible prop, bedrock obstacle, or permanent ancient monument.
    /// </summary>
    public static PropDestructibility Indestructible => new(false, 0f, 0f, 0, false);

    /// <summary>
    /// Creates a destructible prop state with initial full durability and required harvest tool tier.
    /// </summary>
    /// <param name="durability">Total starting health/durability points.</param>
    /// <param name="harvestTier">Minimum tool tier required to harvest (0: hands, 1: wooden/stone, 2: iron, 3: steel/gem).</param>
    /// <returns>A new <see cref="PropDestructibility"/> instance.</returns>
    public static PropDestructibility Create(float durability, byte harvestTier = 1) =>
        new(true, durability, durability, harvestTier, false);

    /// <summary>
    /// Creates what a chunk packet says of a damaged prop: what is left of it, with no maximum and no harvest tier of
    /// its own. <see cref="MapProp.WithRemaining"/> puts it over the prop the seed made.
    /// </summary>
    /// <param name="durability">Durability left.</param>
    /// <param name="isDestroyed">Whether nothing is left standing.</param>
    public static PropDestructibility Remaining(float durability, bool isDestroyed) => new(true, 0f, durability, 0, isDestroyed);

    /// <summary>Gets a value indicating whether this says only what is left of a prop (see <see cref="Remaining"/>).</summary>
    public bool IsRemainderOnly => this.IsDestructible && this.MaxDurability <= 0f;

    /// <summary>
    /// Gets the remaining health percentage between 0.0 and 1.0.
    /// </summary>
    public float HealthPercentage =>
        this.MaxDurability > 0.001f ? Math.Clamp(this.CurrentDurability / this.MaxDurability, 0f, 1f) : 1f;

    /// <summary>
    /// Produces a modified state after suffering durability damage.
    /// </summary>
    /// <param name="damageAmount">Damage points inflicted.</param>
    /// <returns>Updated destructibility record.</returns>
    public PropDestructibility ApplyDamage(float damageAmount)
    {
        if (!this.IsDestructible || this.IsDestroyed)
        {
            return this;
        }

        float remaining = MathF.Max(0f, this.CurrentDurability - damageAmount);
        bool destroyed = remaining <= 0f;
        return new PropDestructibility(this.IsDestructible, this.MaxDurability, remaining, this.HarvestTier, destroyed);
    }
}
