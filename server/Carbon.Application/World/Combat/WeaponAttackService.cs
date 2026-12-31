// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Combat.Projectiles;
using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Application.World.Stamina;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Combat;

/// <summary>
/// A shot or a swing with what the hand holds: who it reaches, whether it can be paid for, its wait, and then the arrow
/// or the blow. Called only under the world lock.
/// </summary>
internal sealed class WeaponAttackService(
    StrikeTargets targets,
    PropSwingTarget swingTarget,
    StaminaService stamina,
    WorldTables tables,
    SwingCadence cadence,
    WeaponShot shot,
    MeleeSwing melee)
{
    private readonly StrikeTargets _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly PropSwingTarget _swingTarget = swingTarget ?? throw new ArgumentNullException(nameof(swingTarget));
    private readonly StaminaService _stamina = stamina ?? throw new ArgumentNullException(nameof(stamina));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly SwingCadence _cadence = cadence ?? throw new ArgumentNullException(nameof(cadence));
    private readonly WeaponShot _shot = shot ?? throw new ArgumentNullException(nameof(shot));
    private readonly MeleeSwing _melee = melee ?? throw new ArgumentNullException(nameof(melee));

    public void Attack(PlayerState state, in ItemSlot held, Vector2 origin, Vector2 aimDir)
    {
        ItemArchetype? ranged = held.Quantity > 0 &&
            _tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? weapon) &&
            weapon.ProjectileSpeed > 0f
                ? weapon
                : null;

        float reach = 0f;
        int hitCount = ranged is null ? _targets.FindForSwing(state, in held, origin, aimDir, out reach) : 0;

        // ADR-033 amendment: a melee, tool or bare-hand swing pays only when it reaches a target (a monster, or a prop or
        // structure in reach). A whiff is free but still starts the cooldown. A shot pays on release: the shot is spent.
        // A paid swing the player cannot afford is refused: no cooldown, no damage, no wear.
        bool connects = ranged is not null || hitCount > 0 || (state.Bout is null && _swingTarget.HasStrikeTarget(state, origin, aimDir));

        // A shot needs mana and stamina: both are checked before either is paid, so a refused shot costs nothing.
        RangedMasteryBonus mastery = default;
        float manaCost = 0f;
        if (ranged is not null)
        {
            mastery = SkillMasteryPolicy.EvaluateRanged(ranged, _tables.Skills, state.Progression);
            manaCost = mastery.ShotManaCost(ranged.AttackManaCost);
            if (!state.HasMana(manaCost))
            {
                return;
            }
        }

        if (connects && !_stamina.TrySpend(state, _stamina.GetSwingCost(state, _tables.ItemRules, in held)))
        {
            return;
        }

        _ = state.TrySpendMana(manaCost);
        _cadence.Start(state);

        if (ranged is not null)
        {
            _shot.Fire(state, in held, ranged, mastery, origin, aimDir);
        }
        else
        {
            _melee.Swing(state, in held, origin, aimDir, _targets.Found[..hitCount], reach);
        }
    }
}
