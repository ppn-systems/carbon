// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Components;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Combat.Statuses;

/// <summary>
/// What several effects do together: the multipliers multiply, stunned or rooted stands still, and the view never
/// shrinks below its floor. Start from <see cref="Empty"/> and add each effect.
/// </summary>
public struct StatusFold
{
    private float _moveSpeed;
    private float _healthRegen;
    private float _staminaRegen;
    private float _damageDealt;
    private float _viewRadius;
    private float _harvestYield;
    private CrowdControlMask _control;

    /// <summary>Gets the fold of no effects.</summary>
    public static StatusFold Empty => new()
    {
        _moveSpeed = 1f,
        _healthRegen = 1f,
        _staminaRegen = 1f,
        _damageDealt = 1f,
        _viewRadius = 1f,
        _harvestYield = 1f,
    };

    /// <summary>Gets the movement speed scale; 0 while held.</summary>
    public readonly float MoveSpeed => HoldsStill(_control) ? 0f : _moveSpeed;

    /// <summary>Gets the crowd control of the effects together.</summary>
    public readonly CrowdControlMask Control => _control;

    /// <summary>Gets the health regeneration multiplier.</summary>
    public readonly float HealthRegen => _healthRegen;

    /// <summary>Gets the stamina regeneration multiplier.</summary>
    public readonly float StaminaRegen => _staminaRegen;

    /// <summary>Gets the multiplier on damage dealt.</summary>
    public readonly float DamageDealt => _damageDealt;

    /// <summary>Gets the view radius multiplier, never below <see cref="StatusEffectDefinition.MinViewRadiusMultiplier"/>.</summary>
    public readonly float ViewRadius => MathF.Max(StatusEffectDefinition.MinViewRadiusMultiplier, _viewRadius);

    /// <summary>Gets the harvest yield multiplier (ADR-126 D11).</summary>
    public readonly float HarvestYield => _harvestYield;

    /// <summary>Gets what <paramref name="effects"/> do together.</summary>
    public static StatusFold Of(ReadOnlySpan<ActiveStatusEffect> effects)
    {
        StatusFold fold = Empty;
        for (int i = 0; i < effects.Length; i++)
        {
            fold.Add(effects[i].Values.ControlMask, effects[i].Values.Modifiers);
        }

        return fold;
    }

    /// <summary>Gets the crowd control of <paramref name="effects"/> together.</summary>
    public static CrowdControlMask ControlMaskOf(ReadOnlySpan<ActiveStatusEffect> effects)
    {
        CrowdControlMask mask = CrowdControlMask.None;
        for (int i = 0; i < effects.Length; i++)
        {
            mask |= effects[i].Values.ControlMask;
        }

        return mask;
    }

    /// <summary>Gets the look of <paramref name="effects"/> together (ADR-067).</summary>
    public static ActorVisualEffectMask VisualMaskOf(ReadOnlySpan<ActiveStatusEffect> effects)
    {
        ActorVisualEffectMask mask = ActorVisualEffectMask.None;
        for (int i = 0; i < effects.Length; i++)
        {
            mask |= effects[i].Values.VisualMask;
        }

        return mask;
    }

    /// <summary>Gets whether water puts out any of <paramref name="effects"/>.</summary>
    public static bool AnyExtinguishedByWater(ReadOnlySpan<ActiveStatusEffect> effects)
    {
        for (int i = 0; i < effects.Length; i++)
        {
            if (effects[i].Values.ExtinguishedByWater)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether <paramref name="control"/> keeps a body where it stands.</summary>
    public static bool HoldsStill(CrowdControlMask control) => (control & (CrowdControlMask.Stunned | CrowdControlMask.Rooted)) != 0;

    /// <summary>
    /// Gets whether <paramref name="control"/> forbids a cast that would move the caster: a body that is held still does
    /// not dash. A skill that leaves the body where it is works.
    /// </summary>
    public static bool ForbidsCast(bool movesCaster, CrowdControlMask control) => movesCaster && HoldsStill(control);

    /// <summary>Adds one effect's crowd control and multipliers.</summary>
    public void Add(CrowdControlMask control, in StatusModifiers modifiers)
    {
        _control |= control;
        _moveSpeed *= modifiers.MoveSpeed;
        _healthRegen *= modifiers.HealthRegen;
        _staminaRegen *= modifiers.StaminaRegen;
        _damageDealt *= modifiers.DamageDealt;
        _viewRadius *= modifiers.ViewRadius;
    }

    /// <summary>Adds one effect's harvest yield, which its definition in effect says.</summary>
    public void AddHarvestYield(float multiplier) => _harvestYield *= multiplier;
}
