// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Death;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Water;
using Carbon.Contracts.Common;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Components;

namespace Carbon.Application.World.Admin.Acts;

/// <summary>An operator heals and feeds. Call under the world lock.</summary>
internal sealed class AdminVitals(
    AdminTargets targets,
    WorldSimulation simulation,
    BoutExits bouts,
    PlayerRevival revival,
    ICharacterChanges characters) : IAdminAct
{
    public ReadOnlySpan<WorldAdminActionKind> Kinds => [WorldAdminActionKind.HealPlayer, WorldAdminActionKind.FeedPlayer];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request) =>
        request.Kind == WorldAdminActionKind.HealPlayer ? this.HealPlayerLocked(request)
        : this.FeedPlayerLocked(request);

    private WorldAdminOutcome HealPlayerLocked(WorldAdminRequest req)
    {
        if (!targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        bouts.LeaveBout(target);
        if (target.IsDead)
        {
            revival.Revive(target, teleportToSanctuary: false);
        }
        else
        {
            simulation.Entities.SetHealth(target.Entity, new HealthComponent(target.Stats.MaxHealth, target.Stats.MaxHealth));
            simulation.MarkDirty(target.Entity, EntityDirtyMask.Health);
            target.RefillVitals();
            OxygenService.RefillBreath(target);
            target.IsStatsDirty = true;
            characters.MarkDirty(target, inventoryChanged: false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    // Feeding ends no bout: it gives nothing a duel is fought with.
    private WorldAdminOutcome FeedPlayerLocked(WorldAdminRequest req)
    {
        if (!targets.TryFindOutOfWarLocked(req, out PlayerState? target, out WorldAdminOutcome refusal))
        {
            return refusal;
        }

        if (simulation.Entities.HasComponent<NeedsComponent>(target.Entity))
        {
            ref NeedsComponent needs = ref simulation.Entities.GetComponent<NeedsComponent>(target.Entity);
            needs.Food = needs.FoodMax;
            needs.Rest = needs.RestMax;
            needs.Malnutrition = 0f;
            needs.StarvationTimer = 0f;
            needs.Hunger = HungerState.Fed;
            needs.Fatigue = RestState.Rested;
        }

        target.IsStatsDirty = true;
        characters.MarkDirty(target, inventoryChanged: false);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }
}
