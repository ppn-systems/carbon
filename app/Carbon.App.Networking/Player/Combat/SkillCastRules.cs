// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Networking.Core;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Progression.Skills;

namespace Carbon.App.Networking.Player.Combat;

/// <summary>Whether a skill may be cast, with the notice when it may not, what it costs and what it makes wait.</summary>
internal sealed class SkillCastRules
{
    private readonly ReplicatedWorld _world;
    private readonly LocalPlayerState _local;
    private readonly StatusEffectState _statusEffects;
    private readonly FlightBody _body;
    private readonly SyncedSkillCatalog _skills;
    private readonly SessionFeedback _feedback;

    /// <summary>Initializes the rules.</summary>
    public SkillCastRules(
        ReplicatedWorld world,
        LocalPlayerState local,
        StatusEffectState statusEffects,
        FlightBody body,
        SyncedSkillCatalog skills,
        SessionFeedback feedback)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _body = body ?? throw new ArgumentNullException(nameof(body));
        _skills = skills ?? throw new ArgumentNullException(nameof(skills));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    }

    /// <summary>Finds the skill and the code that casts it; <c>false</c> for one that cannot be sent.</summary>
    public bool TryFind(ushort skillId, out byte abilityCode, out SkillDefinition skill)
    {
        abilityCode = AbilityInputEncoding.EncodeSkill(skillId);
        skill = null!;
        if (abilityCode == 0 || // the code of hotbar slot 1: sending it would use that item
            !_skills.Current.TryGet(skillId, out SkillDefinition? found) ||
            found is null)
        {
            return false;
        }

        skill = found;
        return true;
    }

    /// <summary>
    /// Gets the price of casting <paramref name="skill"/> now; <c>false</c> when the hero may not. Another race's skill,
    /// a war's hold and a running wait are silent. The stamina is left to the meter that pays it.
    /// </summary>
    public bool TryPrice(SkillDefinition skill, out SkillCastPrice price)
    {
        ArgumentNullException.ThrowIfNull(skill);
        price = default;
        if (_body.IsHeldByWar) // the server refuses it: nothing is paid and no wait begins
        {
            return false;
        }

        bool raceAllowed;
        byte rank;
        float mana;
        float maxMana;
        float maxStamina;
        float cooldown;
        bool locked;
        lock (_world.Gate)
        {
            raceAllowed = SkillCatalog.CanRaceAccessSkill(skill, _local.Growth.RaceId, _local.Growth.Progression.UnlockedSkillMask);
            rank = _local.Growth.Progression.GetSkillRank(skill.Id);
            mana = _local.Vitals.Mana;
            maxMana = _local.Vitals.MaxMana;
            maxStamina = _local.Vitals.MaxStamina;
            cooldown = _local.Waits.Cooldowns.GetValueOrDefault(skill.Id);
            locked = _local.Waits.IsLocked;
        }

        if (!raceAllowed)
        {
            return false;
        }

        if (rank == 0)
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get("hud.skill_locked")));
            return false;
        }

        SkillSpec spec = skill.EvaluateRank(rank);
        if (cooldown > 0.05f || locked)
        {
            return false;
        }

        if (StatusFold.ForbidsCast(skill.MovesCaster, _statusEffects.ControlMask()))
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get("hud.skills.no_cast_held")));
            return false;
        }

        float manaCost = spec.ComputeManaCost(maxMana);
        if (mana < manaCost)
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get("hud.not_enough_mana")));
            return false;
        }

        price = new SkillCastPrice(spec, manaCost, spec.ComputeStaminaCost(maxStamina));
        return true;
    }

    /// <summary>Predicts the mana spent and the waits that begin with the cast.</summary>
    public void Spend(ushort skillId, in SkillCastPrice price)
    {
        lock (_world.Gate)
        {
            _local.Vitals.SpendMana(price.Mana);
            _local.Waits.Predict(skillId, price.Spec.CooldownSeconds, price.Spec.CastLockSeconds);
        }
    }
}
