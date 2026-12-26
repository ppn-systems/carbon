// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Attacks;

/// <summary>What weapon enchantments add to a blow (ADR-052): the bane and executioner lines.</summary>
public static class WeaponEnchantDamage
{
    /// <summary>The share of its health below which a target takes the executioner line.</summary>
    public const float ExecuteHealthFraction = 0.25f;

    /// <summary>Gets a blow with what the lines add to it, before armor.</summary>
    /// <param name="damage">Damage of the blow.</param>
    /// <param name="banePercent">Bane percent against this target; 0 when none applies.</param>
    /// <param name="executePercent">Executioner percent of the attacker.</param>
    /// <param name="health">Health of the target.</param>
    /// <param name="maxHealth">Full health of the target; 0 for a target without health.</param>
    /// <returns>The scaled damage.</returns>
    public static float Scale(float damage, float banePercent, float executePercent, float health, float maxHealth)
    {
        float percent = banePercent;
        if (executePercent > 0f && maxHealth > 0f && health < maxHealth * ExecuteHealthFraction)
        {
            percent += executePercent;
        }

        return percent > 0f ? damage * (1f + (percent * 0.01f)) : damage;
    }
}
