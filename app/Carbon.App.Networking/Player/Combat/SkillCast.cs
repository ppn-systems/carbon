// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.App.Networking.Player.Movement;
using Carbon.Progression.Skills;

namespace Carbon.App.Networking.Player.Combat;

/// <summary>A cast: the price is paid, the hero poses, the effect is shown and the server is told.</summary>
internal sealed class SkillCast
{
    private readonly PacketOutbox _outbox;
    private readonly FlightBody _body;
    private readonly Riding _riding;
    private readonly StaminaSession _stamina;
    private readonly SkillCastRules _rules;
    private readonly OwnActs _acts;
    private readonly AimedAttack _attack;
    private readonly SessionFeedback _feedback;

    /// <summary>Initializes the cast.</summary>
    public SkillCast(
        PacketOutbox outbox,
        FlightBody body,
        Riding riding,
        StaminaSession stamina,
        SkillCastRules rules,
        OwnActs acts,
        AimedAttack attack,
        SessionFeedback feedback)
    {
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _body = body ?? throw new ArgumentNullException(nameof(body));
        _riding = riding ?? throw new ArgumentNullException(nameof(riding));
        _stamina = stamina ?? throw new ArgumentNullException(nameof(stamina));
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _attack = attack ?? throw new ArgumentNullException(nameof(attack));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    }

    /// <inheritdoc cref="Abstractions.World.Ports.IHeroRequests.TryCastSkill"/>
    public bool TryCast(ushort skillId, Vector2 aimWorldPosition)
    {
        // The server refuses a cast while a war holds the hero: nothing is paid and no wait begins.
        if (!_outbox.CanSend || _body.IsHeldByWar || !_rules.TryFind(skillId, out byte abilityCode, out SkillDefinition skill))
        {
            return false;
        }

        bool aboard = _riding.IsAboardNow();
        if (aboard || _riding.IsRidingNow())
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get(aboard ? "hud.skills.no_cast_boat" : "hud.skills.no_cast_riding")));
            return false;
        }

        if (!_rules.TryPrice(skill, out SkillCastPrice price) || !_stamina.TryPredictSpend(price.Stamina))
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
