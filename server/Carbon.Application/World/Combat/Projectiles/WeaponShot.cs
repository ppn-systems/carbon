// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Primitives.Time;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Combat.Projectiles;

/// <summary>One shot of a ranged weapon that is already paid for. Called only under the world lock.</summary>
internal sealed class WeaponShot(
    CombatAnnouncer announcer,
    ProjectileService projectiles,
    CriticalRolls criticals,
    EquipmentWearService wear,
    WorldTables tables,
    int tickRate)
{
    private readonly CombatAnnouncer _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
    private readonly ProjectileService _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
    private readonly CriticalRolls _criticals = criticals ?? throw new ArgumentNullException(nameof(criticals));
    private readonly EquipmentWearService _wear = wear ?? throw new ArgumentNullException(nameof(wear));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));

    public void Fire(PlayerState state, in ItemSlot held, ItemArchetype ranged, RangedMasteryBonus mastery, Vector2 origin, Vector2 aimDir)
    {
        CombatStrikeEvaluation strike = ToolUsagePolicy.EvaluateCombatStrike(_tables.ItemRules, in held, state.Stats.DamageBonus);
        bool critical = _criticals.Roll(state);

        // Staffs (MagicFocus) scale with spell power + Arcane Focus; bows with physical attack + Bow Mastery (ADR-021 D4).
        float scale = (mastery.UsesSpellPower ? state.Stats.SpellPowerMultiplier : state.Stats.AttackMultiplier) * mastery.DamageMultiplier;
        float damage = CombatRoll.ApplyCritical(strike.Damage * scale, critical, state.Stats.CritDamage);
        float baseSpeed = ranged.ProjectileSpeed * mastery.ProjectileSpeedMultiplier;

        // ADR-052 long reach: a faster shot over the same flight time also carries further.
        float speed = baseSpeed * (1f + state.Enchants.Fraction(EnchantEffect.ProjectileSpeedPercent));

        if (state.Bout is null && strike.DurabilityLoss > 0f)
        {
            _wear.WearHeldAndSend(state, in held, strike.DurabilityLoss);
        }

        _announcer.QueueSkillCast(origin, aimDir, state.Session.PlayerNetworkId, AbilityInputEncoding.EncodePlayerProjectileCast(ranged.ProjectileArchetype));

        uint lifeTicks = (uint)Math.Max(12, SimulationTicks.RoundedUp(ranged.AttackRange / baseSpeed, tickRate));
        _ = _projectiles.Spawn(
            origin + (aimDir * 10f),
            new ProjectileState(
                    Entity: default,
                    OwnerNetworkId: state.Session.PlayerNetworkId,
                    OwnerConnectionId: state.Session.ConnectionId,
                    FromPlayer: true,
                    VisualArchetype: ranged.ProjectileArchetype,
                    Damage: damage,
                    IsCritical: critical,
                    Velocity: aimDir * speed,
                    RemainingTicks: lifeTicks,
                    IsWeaponShot: true,
                    BoutId: state.Bout?.BoutId ?? 0U,
                    DamageKind: mastery.UsesSpellPower ? DamageKind.Magical : DamageKind.Physical,
                    Shooter: origin));
    }
}
