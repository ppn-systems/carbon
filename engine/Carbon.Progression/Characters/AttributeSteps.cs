// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Growth;
using Carbon.Progression.Config;

namespace Carbon.Progression.Characters;

/// <summary>
/// The price of attribute steps and how far the power realm of a hero lets an attribute go (ADR-080, ADR-081).
/// Evaluation allocates nothing.
/// </summary>
public sealed class AttributeSteps
{
    private readonly AttributeCostsConfig _costs;
    private readonly PowerRealmConfig _realms;
    private readonly AttributeEffectsConfig _effects;

    /// <summary>Initializes the rule over the validated cost curves, realms and per-attribute effects of <c>progression.json</c>.</summary>
    public AttributeSteps(AttributeCostsConfig costs, PowerRealmConfig realms, AttributeEffectsConfig effects)
    {
        _costs = costs ?? throw new ArgumentNullException(nameof(costs));
        _realms = realms ?? throw new ArgumentNullException(nameof(realms));
        _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    }

    /// <summary>Returns the TN cost curve and step cap for <paramref name="attribute"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="attribute"/> is not a direct attribute.</exception>
    public AttributeCostConfig GetAttributeCost(PrimaryAttributeId attribute) => _costs.Get(attribute);

    /// <summary>
    /// Computes 100% of total Potential (TN) spent across all 9 direct attributes (<c>0..8</c>) using 128-bit saturating arithmetic (ADR-081).
    /// </summary>
    /// <param name="stepsByAttribute">Allocated steps, indexed by <see cref="PrimaryAttributeId"/>.</param>
    public ulong ComputeTotalSpentPotential(ReadOnlySpan<uint> stepsByAttribute)
    {
        UInt128 total = 0;
        for (int i = 0; i <= (int)PrimaryAttributeId.Agility && i < stepsByAttribute.Length; i++)
        {
            PrimaryAttributeId attr = (PrimaryAttributeId)i;
            uint steps = stepsByAttribute[i];
            if (steps > 0U && _effects.Get(attr) is not null)
            {
                total += this.GetAttributeCost(attr).ComputeBatchCost(0U, steps);
            }
        }

        return total >= ulong.MaxValue ? ulong.MaxValue : (ulong)total;
    }

    /// <summary>
    /// Returns the effective step cap for <paramref name="attribute"/> at <paramref name="playerPower"/>, combining
    /// the attribute's absolute cap (<see cref="AttributeCostConfig.MaxSteps"/>) and the current Dark Fantasy power
    /// realm's cap (<see cref="PowerRealmTierConfig.MaxCoreSteps"/> / <see cref="PowerRealmTierConfig.MaxSpecialSteps"/>).
    /// Returns <c>0</c> when uncapped.
    /// </summary>
    public uint GetEffectiveMaxSteps(PrimaryAttributeId attribute, ulong playerPower)
    {
        AttributeCostConfig costCurve = this.GetAttributeCost(attribute);
        PowerRealmTierConfig realm = _realms.Resolve(playerPower);
        uint realmCap = costCurve.IsCapped ? realm.MaxSpecialSteps : realm.MaxCoreSteps;
        if (costCurve.MaxSteps == 0U)
        {
            return realmCap;
        }

        return realmCap == 0U ? costCurve.MaxSteps : Math.Min(costCurve.MaxSteps, realmCap);
    }

    /// <summary>Returns the remaining allocatable steps for <paramref name="attribute"/> at <paramref name="playerPower"/>.</summary>
    public uint GetRemainingSteps(PrimaryAttributeId attribute, uint currentSteps, ulong playerPower)
    {
        uint effectiveMax = this.GetEffectiveMaxSteps(attribute, playerPower);
        return effectiveMax == 0U ? uint.MaxValue : (currentSteps >= effectiveMax ? 0U : effectiveMax - currentSteps);
    }

    /// <summary>
    /// Returns the lowest higher power realm tier that unlocks additional steps for <paramref name="attribute"/>,
    /// or <see langword="null"/> if not currently realm-locked or already at the permanent attribute cap.
    /// </summary>
    public PowerRealmTierConfig? ResolveRequiredRealmForMoreSteps(PrimaryAttributeId attribute, uint currentSteps, ulong playerPower)
    {
        if (this.GetRemainingSteps(attribute, currentSteps, playerPower) > 0U)
        {
            return null;
        }

        AttributeCostConfig costCurve = this.GetAttributeCost(attribute);
        if (costCurve.MaxSteps > 0U && currentSteps >= costCurve.MaxSteps)
        {
            return null;
        }

        PowerRealmTierConfig currentRealm = _realms.Resolve(playerPower);
        IReadOnlyList<PowerRealmTierConfig> tiers = _realms.Tiers;
        for (int i = 0; i < tiers.Count; i++)
        {
            PowerRealmTierConfig candidate = tiers[i];
            if (candidate.Tier <= currentRealm.Tier)
            {
                continue;
            }

            uint nextMax = this.GetEffectiveMaxSteps(attribute, candidate.MinPower);
            if (nextMax == 0U || nextMax > currentSteps)
            {
                return candidate;
            }
        }

        return null;
    }
}
