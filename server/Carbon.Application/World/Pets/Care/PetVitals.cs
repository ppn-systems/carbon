// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Care;

/// <summary>Shows a change of a pet's health on its entity, to its owner and to the save. Call under the world lock.</summary>
internal sealed class PetVitals
{
    private readonly WorldSimulation _simulation;
    private readonly ICharacterChanges _changes;

    public PetVitals(WorldSimulation simulation, ICharacterChanges changes)
    {
        _simulation = simulation;
        _changes = changes;
    }

    public void ShowHealthLocked(PlayerState owner, PetRules rules, PetRecord pet)
    {
        float max = rules.MaxHealth(pet.Level);
        _simulation.Entities.SetHealth(owner.Companion.Body.Entity, new HealthComponent(max * pet.Health, max));
        _simulation.MarkDirty(owner.Companion.Body.Entity, EntityDirtyMask.Health);
        owner.Companion.News.Stir();
        _changes.MarkDirty(owner, inventoryChanged: false);
    }
}
