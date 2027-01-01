// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Pets;
using Carbon.Creatures.Pets;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Pets.Combat;

/// <summary>A pet's bite, which is a small part of its owner's strike and counts as the owner's hit (ADR-104 D3).</summary>
internal sealed class PetBite
{
    private readonly Entity[] _target = new Entity[1];
    private readonly IPetStrikes _monsters;
    private readonly WorldTables _tables;
    private readonly PetSlow _slow;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;

    public PetBite(IPetStrikes monsters, WorldTables tables, PetSlow slow, IWorldClock clock, ushort tickRate)
    {
        _monsters = monsters;
        _tables = tables;
        _slow = slow;
        _clock = clock;
        _tickRate = tickRate;
    }

    public void BiteLocked(PlayerState owner, PetRules rules, PetRecord pet, Entity monster, Vector2 ownerPosition)
    {
        PetAim aim = owner.Companion.Aim;
        ulong now = _clock.CurrentTick;
        if (!aim.CanBite(now))
        {
            return;
        }

        ItemSlot held = owner.Session.SelectedHotbarSlot < owner.Inventory.Capacity
            ? owner.Inventory.GetSlot(owner.Session.SelectedHotbarSlot)
            : ItemSlot.Empty;
        float strike = ToolUsagePolicy.EvaluateCombatStrike(_tables.ItemRules, in held, owner.Stats.DamageBonus).Damage * owner.Stats.AttackMultiplier;
        _target[0] = monster;
        aim.BeginBite(now + SimulationTicks.CutOff(rules.Settings.BiteSeconds, _tickRate));
        _ = _monsters.ApplyMonsterHits(
            owner,
            _target,
            new PlayerBlow(
                From: ownerPosition,
                Aim: Vector2.Zero,
                Damage: rules.BiteDamage(strike, pet.Level),
                IsCritical: false,
                KnockbackSpeed: 0f,
                StrikerNetworkId: owner.Companion.Body.NetworkId));
        aim.EndBite();
        _slow.ApplyLocked(owner, rules, pet, monster);
    }
}
