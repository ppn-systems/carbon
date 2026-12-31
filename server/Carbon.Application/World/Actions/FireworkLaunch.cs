// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Items.Definitions;
using Carbon.Primitives.Time;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actions;

/// <summary>Lights a firework: one-use, only for the eyes, seen by everyone who sees the player (ADR-109 D5).</summary>
internal sealed class FireworkLaunch(
    AbilityCooldowns cooldowns,
    WorldSimulation simulation,
    CombatAnnouncer announcer,
    WorldTables tables,
    HeldItemUse held,
    int tickRate)
{
    private readonly AbilityCooldowns _cooldowns = cooldowns ?? throw new ArgumentNullException(nameof(cooldowns));
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly CombatAnnouncer _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly HeldItemUse _held = held ?? throw new ArgumentNullException(nameof(held));

    /// <summary>Launches the firework in hand unless the player's last one is too recent.</summary>
    public void Launch(PlayerState state, ItemArchetype item)
    {
        if (!_cooldowns.IsReady(state.Entity, AbilityIds.Firework) || !_held.TryTakeOne(state))
        {
            return;
        }

        float pause = _tables.Festivals?.FireworkCooldownSeconds ?? 3f;
        _cooldowns.Start(state.Entity, AbilityIds.Firework, (uint)SimulationTicks.RoundedUp(pause, tickRate));
        _held.Used(state, item.Id, inventoryChanged: true);
        _announcer.QueueSkillCast(
            _simulation.Entities.GetTransform(state.Entity).Position,
            -Vector2.UnitY,
            state.Session.PlayerNetworkId,
            AbilityInputEncoding.EncodeFireworkCast(item.Firework));
    }
}
