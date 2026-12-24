// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;

namespace Carbon.Progression.Config;

/// <summary>
/// Dark Fantasy power realm progression thresholds (ADR-080).
/// All lookups are zero-allocation over the pre-validated <see cref="Tiers"/> table.
/// </summary>
public sealed class PowerRealmConfig
{
    private static readonly PowerRealmTierConfig[] s_defaultTiers =
    [
        new() { Tier = 1, Code = "forsaken_stray", MinPower = 0UL, MaxCoreSteps = 25U, MaxSpecialSteps = 2U },
        new() { Tier = 2, Code = "ash_initiate", MinPower = 10_000UL, MaxCoreSteps = 50U, MaxSpecialSteps = 4U },
        new() { Tier = 3, Code = "ironblood_wanderer", MinPower = 50_000UL, MaxCoreSteps = 80U, MaxSpecialSteps = 6U },
        new() { Tier = 4, Code = "blackbrand_warden", MinPower = 250_000UL, MaxCoreSteps = 120U, MaxSpecialSteps = 8U },
        new() { Tier = 5, Code = "bloodsworn_knight", MinPower = 1_500_000UL, MaxCoreSteps = 180U, MaxSpecialSteps = 10U },
        new() { Tier = 6, Code = "abysswalker", MinPower = 10_000_000UL, MaxCoreSteps = 260U, MaxSpecialSteps = 12U },
        new() { Tier = 7, Code = "runebound_inquisitor", MinPower = 50_000_000UL, MaxCoreSteps = 360U, MaxSpecialSteps = 14U },
        new() { Tier = 8, Code = "dreadlord_of_dusk", MinPower = 250_000_000UL, MaxCoreSteps = 500U, MaxSpecialSteps = 16U },
        new() { Tier = 9, Code = "voidcrown_sovereign", MinPower = 1_500_000_000UL, MaxCoreSteps = 700U, MaxSpecialSteps = 18U },
        new() { Tier = 10, Code = "eclipsed_demigod", MinPower = 10_000_000_000UL, MaxCoreSteps = 1_000U, MaxSpecialSteps = 19U },
        new() { Tier = 11, Code = "harbinger_of_ruin", MinPower = 50_000_000_000UL, MaxCoreSteps = 1_500U, MaxSpecialSteps = 20U },
        new() { Tier = 12, Code = "abyssal_elder_god", MinPower = 200_000_000_000UL, MaxCoreSteps = 0U, MaxSpecialSteps = 20U },
    ];

    /// <summary>Ordered Dark Fantasy realm tiers from lowest to highest.</summary>
    public IReadOnlyList<PowerRealmTierConfig> Tiers { get; init; } = s_defaultTiers;

    /// <summary>Resolves the realm tier corresponding to <paramref name="power"/>.</summary>
    public PowerRealmTierConfig Resolve(ulong power)
    {
        IReadOnlyList<PowerRealmTierConfig> tiers = this.Tiers.Count > 0 ? this.Tiers : s_defaultTiers;
        for (int i = tiers.Count - 1; i >= 0; i--)
        {
            if (power >= tiers[i].MinPower)
            {
                return tiers[i];
            }
        }

        return tiers[0];
    }

    /// <summary>Gets the realm of <paramref name="power"/>, the next one and how far the way to it is.</summary>
    public PowerRealmProgress ProgressOf(ulong power)
    {
        IReadOnlyList<PowerRealmTierConfig> tiers = this.Tiers.Count > 0 ? this.Tiers : s_defaultTiers;
        int index = tiers.Count - 1;
        while (index > 0 && power < tiers[index].MinPower)
        {
            index--;
        }

        PowerRealmTierConfig current = tiers[index];
        if (index == tiers.Count - 1)
        {
            return new PowerRealmProgress(current, null, 1f);
        }

        PowerRealmTierConfig next = tiers[index + 1];
        ulong done = power > current.MinPower ? power - current.MinPower : 0UL;
        float share = Math.Clamp((float)((double)done / (next.MinPower - current.MinPower)), 0f, 1f);
        return new PowerRealmProgress(current, next, share);
    }

    /// <summary>Resolves only the numeric realm tier (<c>1..N</c>) for <paramref name="power"/>.</summary>
    public byte ResolveTier(ulong power) => this.Resolve(power).Tier;

    /// <summary>
    /// Returns <see langword="true"/> when advancing from <paramref name="previousPower"/> to
    /// <paramref name="currentPower"/> enters a strictly higher Dark Fantasy realm.
    /// </summary>
    public bool CrossedRealm(ulong previousPower, ulong currentPower, out PowerRealmTierConfig enteredRealm)
    {
        if (currentPower <= previousPower)
        {
            enteredRealm = this.Resolve(currentPower);
            return false;
        }

        PowerRealmTierConfig prev = this.Resolve(previousPower);
        PowerRealmTierConfig curr = this.Resolve(currentPower);
        enteredRealm = curr;
        return curr.Tier > prev.Tier;
    }

    /// <summary>Validates that <see cref="Tiers"/> is non-empty, starts at 0 SM, and has strictly ascending tiers and thresholds.</summary>
    internal void Validate()
    {
        if (this.Tiers is null || this.Tiers.Count == 0)
        {
            throw new InvalidDataException("progression.json powerRealms.tiers must contain at least one tier.");
        }

        if (this.Tiers[0].MinPower != 0UL)
        {
            throw new InvalidDataException("progression.json powerRealms.tiers[0].minPower must be 0.");
        }

        byte prevTier = 0;
        ulong prevMin = 0UL;
        uint prevCore = 0U;
        uint prevSpecial = 0U;
        for (int i = 0; i < this.Tiers.Count; i++)
        {
            PowerRealmTierConfig tier = this.Tiers[i];
            if (tier is null || string.IsNullOrWhiteSpace(tier.Code))
            {
                throw new InvalidDataException($"progression.json powerRealms.tiers[{i}] must have a non-empty code.");
            }

            if (tier.Tier <= prevTier)
            {
                throw new InvalidDataException($"progression.json powerRealms.tiers[{i}].tier must be strictly ascending.");
            }

            if (i > 0 && tier.MinPower <= prevMin)
            {
                throw new InvalidDataException($"progression.json powerRealms.tiers[{i}].minPower must be strictly ascending.");
            }

            uint effCore = tier.MaxCoreSteps == 0U ? uint.MaxValue : tier.MaxCoreSteps;
            uint effSpecial = tier.MaxSpecialSteps == 0U ? uint.MaxValue : tier.MaxSpecialSteps;
            if (i > 0 && effCore < prevCore)
            {
                throw new InvalidDataException($"progression.json powerRealms.tiers[{i}].maxCoreSteps must not decrease across realms.");
            }

            if (i > 0 && effSpecial < prevSpecial)
            {
                throw new InvalidDataException($"progression.json powerRealms.tiers[{i}].maxSpecialSteps must not decrease across realms.");
            }

            _ = tier.NoticeArgs;
            prevTier = tier.Tier;
            prevMin = tier.MinPower;
            prevCore = effCore;
            prevSpecial = effSpecial;
        }
    }
}
