// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>What the next point of an attribute is to the hero now: how many it has, how far it may go and what it costs.</summary>
/// <param name="Points">Points spent in the attribute.</param>
/// <param name="Max">The most points this realm allows; 0 without a cap.</param>
/// <param name="Cost">Potential the next point costs.</param>
/// <param name="Open">Whether a further point is allowed.</param>
/// <param name="Affordable">Whether the hero's Potential pays for it.</param>
internal readonly record struct AttributeOffer(uint Points, uint Max, ulong Cost, bool Open, bool Affordable)
{
    /// <summary>Gets whether the next point can be bought.</summary>
    public bool CanBuy => this.Open && this.Affordable;

    /// <summary>Gets the offer of <paramref name="attribute"/>; nothing is open before the rules are synced.</summary>
    public static AttributeOffer For(IWorldCombatView combat, PrimaryAttributeId attribute)
    {
        ArgumentNullException.ThrowIfNull(combat);
        uint points = combat.Growth.GetAttributePoints(attribute);
        if (combat.Progression?.Current is not { } config)
        {
            return new AttributeOffer(points, 0U, 0UL, Open: false, Affordable: false);
        }

        ulong power = combat.LocalPlayerPower;
        ulong cost = config.AttributeSteps.GetAttributeCost(attribute).ComputeBatchCost(points, 1);
        return new AttributeOffer(
            points,
            config.AttributeSteps.GetEffectiveMaxSteps(attribute, power),
            cost,
            config.AttributeSteps.GetRemainingSteps(attribute, points, power) > 0U,
            combat.LocalPlayerPotential >= cost);
    }
}
