// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Player;

/// <summary>A cast: the price is paid, the hero poses, the effect is shown and the server is told.</summary>
internal sealed class SkillCast
{
    private readonly PacketOutbox _outbox;
    private readonly LocomotionSession _locomotion;
    private readonly SkillCastRules _rules;
    private readonly OwnActs _acts;
    private readonly AimedAttack _attack;
    private readonly SessionFeedback _feedback;

    /// <summary>Initializes the cast.</summary>
    public SkillCast(
        PacketOutbox outbox,
        LocomotionSession locomotion,
        SkillCastRules rules,
        OwnActs acts,
        AimedAttack attack,
        SessionFeedback feedback)
    {
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _attack = attack ?? throw new ArgumentNullException(nameof(attack));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController.TryCastSkill"/>
    public bool TryCast(ushort skillId, Vector2 aimWorldPosition)
    {
        if (!_outbox.CanSend || !_rules.TryFind(skillId, out byte abilityCode, out SkillDefinition skill))
        {
            return false;
        }

        bool aboard = _locomotion.IsAboardNow();
        if (aboard || _locomotion.IsRidingNow())
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get(aboard ? "hud.skills.no_cast_boat" : "hud.skills.no_cast_riding")));
            return false;
        }

        if (!_rules.TryPrice(skill, out SkillCastPrice price) || !_locomotion.TryPredictStaminaSpend(price.Stamina))
        {
            return false;
        }

        _rules.Spend(skillId, in price);

        Vector2 from = _attack.Origin;
        Vector2 aim = _attack.DirectionTo(aimWorldPosition, _acts.Facing);
        SkillSpec spec = price.Spec;
        _acts.PoseHeld(
            ActionAnimationRules.MapSkillAnimKind(skill.AnimArchetype),
            aim,
            SkillVfx.ImpactDistance(from, aimWorldPosition, skill, in spec));

        lock (_feedback.Gate)
        {
            SkillVfx.Emit(_feedback.Vfx, from, aimWorldPosition, aim, skill, in spec);
        }

        _attack.Send(aimWorldPosition, abilityCode);
        return true;
    }
}
