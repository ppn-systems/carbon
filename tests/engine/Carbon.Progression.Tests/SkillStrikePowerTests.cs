// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

public sealed class SkillStrikePowerTests
{
    private static readonly DerivedCharacterStats s_stats =
        new DerivedCharacterStats(100f, 1000f, 100f, 2f, 3f, 1f) with { DamageBonus = 0.5f, SpellPowerMultiplier = 5f };

    [Theory]
    [InlineData(10f)]
    [InlineData(10_000f)]
    public void Damage_OfAWeaponSkill_IsTheWeaponTimesTheAttackAndTheRank(float weapon)
    {
        SkillDefinition skill = First(SkillScalingMode.PhysicalWeapon);
        SkillSpec spec = skill.EvaluateRank(1);

        SkillStrikePower.Damage(skill, in spec, weapon, in s_stats).Should()
            .BeApproximately(weapon * s_stats.AttackMultiplier * spec.DamageMultiplier, 0.01f);
    }

    [Theory]
    [InlineData(10f, 360f)]   // (20 + 0.22 x 1000) x 1.5 is more than the weapon
    [InlineData(10_000f, 10_000f)]
    public void Damage_OfAnArcaneSpell_TakesTheLargerOfWeaponAndMana(float weapon, float power)
    {
        SkillDefinition skill = First(SkillScalingMode.ArcaneSpell);
        SkillSpec spec = skill.EvaluateRank(1);

        SkillStrikePower.Damage(skill, in spec, weapon, in s_stats).Should()
            .BeApproximately(power * s_stats.SpellPowerMultiplier * spec.DamageMultiplier, 0.01f);
    }

    [Theory]
    [InlineData(1, 0f)]
    [InlineData(2, 0.10f)]
    [InlineData(3, 0.20f)]
    [InlineData(4, 0.20f)]
    public void CritBonus_FollowsTheVisualTier(byte tier, float bonus)
    {
        SkillSpec spec = First(SkillScalingMode.PhysicalWeapon).EvaluateRank(1) with { VisualTier = tier };

        SkillStrikePower.CritBonus(in spec).Should().Be(bonus);
    }

    private static SkillDefinition First(SkillScalingMode mode)
    {
        foreach (SkillDefinition skill in SkillCatalog.Skills.All)
        {
            if (skill.ScalingMode == mode)
            {
                return skill;
            }
        }

        throw new System.InvalidOperationException($"No shipped skill scales by {mode}.");
    }
}
