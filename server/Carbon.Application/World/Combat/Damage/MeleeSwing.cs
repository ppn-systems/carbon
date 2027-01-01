// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Construction.Damage;
using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Presence;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>
/// One swing that is already paid for: seen by others, then a blow at what it reaches, or at the world when it reaches
/// nobody. Called only under the world lock.
/// </summary>
internal sealed class MeleeSwing(
    MonsterDamage monsters,
    PropSwing propSwing,
    HeldItemUse use,
    CriticalRolls criticals,
    DuelBlows duel,
    EquipmentWearService wear,
    WorldTables tables)
{
    private const float KnockbackSpeed = 135f;

    private readonly MonsterDamage _monsters = monsters ?? throw new ArgumentNullException(nameof(monsters));
    private readonly PropSwing _propSwing = propSwing ?? throw new ArgumentNullException(nameof(propSwing));
    private readonly HeldItemUse _use = use ?? throw new ArgumentNullException(nameof(use));
    private readonly CriticalRolls _criticals = criticals ?? throw new ArgumentNullException(nameof(criticals));
    private readonly DuelBlows _duel = duel ?? throw new ArgumentNullException(nameof(duel));
    private readonly EquipmentWearService _wear = wear ?? throw new ArgumentNullException(nameof(wear));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));

    /// <summary><paramref name="found"/> is what the swing reaches: monsters, or in a duel only their count matters.</summary>
    public void Swing(PlayerState state, in ItemSlot held, Vector2 origin, Vector2 aimDir, ReadOnlySpan<Entity> found, float reach)
    {
        // The swing is seen whether it meets anything or not; a shot is seen by its cast.
        _use.Show(state, PlayerAct.Swing, in held);

        if (found.IsEmpty)
        {
            if (state.Bout is null)
            {
                _propSwing.SwingAtWorld(state, origin, aimDir, in held);
            }

            return;
        }

        CombatStrikeEvaluation strike = ToolUsagePolicy.EvaluateCombatStrike(_tables.ItemRules, in held, state.Stats.DamageBonus);
        MeleeMasteryBonus mastery = SkillMasteryPolicy.EvaluateMelee(_tables.ItemRules, _tables.Skills, in held, state.Progression);
        bool critical = strike.Outcome == ToolStrikeOutcome.Optimal && _criticals.RollMelee(state, mastery);
        float damage = CombatRoll.ApplyCritical(strike.Damage * state.Stats.AttackMultiplier * mastery.DamageMultiplier, critical, state.Stats.CritDamage);

        if (state.Bout is not null)
        {
            // No wear in a duel.
            _ = _duel.Strike(
                state,
                new PlayerBlow(From: origin, Aim: aimDir, Damage: damage, IsCritical: critical, KnockbackSpeed: KnockbackSpeed, IsWeaponStrike: true),
                reach,
                StrikeTargets.SwingHalfAngle,
                DamageKind.Physical);
            return;
        }

        bool anyDamaged = _monsters.ApplyMonsterHits(
            state,
            found,
            new PlayerBlow(From: origin, Aim: aimDir, Damage: damage, IsCritical: critical, KnockbackSpeed: KnockbackSpeed, IsWeaponStrike: true));
        if (anyDamaged && strike.DurabilityLoss > 0f)
        {
            _wear.WearHeldAndSend(state, in held, strike.DurabilityLoss);
        }
    }
}
