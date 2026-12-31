// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Pets.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Pets;
using Carbon.Application.World.Players.Ports;
using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets;

/// <summary>Puts a pet into the world beside its owner and takes it out again. Call under the world lock.</summary>
internal sealed class PetSpawner : IPetWithdrawal
{
    private readonly WorldSimulation _simulation;
    private readonly NetworkIds _ids;
    private readonly PetIdentities _identities;
    private readonly PetDistraction _distraction;
    private readonly float _entityRadius;

    public PetSpawner(WorldSimulation simulation, NetworkIds ids, PetIdentities identities, PetDistraction distraction, float entityRadius)
    {
        _simulation = simulation;
        _ids = ids;
        _identities = identities;
        _distraction = distraction;
        _entityRadius = entityRadius;
    }

    public void SpawnLocked(PlayerState owner, PetRules rules, PetRecord pet)
    {
        PetCompanion companion = owner.Companion;
        Vector2 position = _simulation.Entities.GetTransform(owner.Entity).Position + PetHabits.Heel;
        ulong networkId = _ids.Next();
        _identities.Add(networkId, owner);
        Entity entity = _simulation.SpawnNetworkEntity(networkId, position, _entityRadius);
        _simulation.Entities.SetCollider(entity, new Collider2D(ColliderKind.Circle, _entityRadius, false, WorldLayers.Pet, 0U));
        _simulation.Entities.SetVelocity(entity, new Velocity2D(Vector2.Zero));
        float max = rules.MaxHealth(pet.Level);
        _simulation.Entities.SetHealth(entity, new HealthComponent(max * pet.Health, max));
        companion.Body.Embody(pet, entity, networkId);
        companion.Aim.Disengage();
        companion.News.Stir();
    }

    public void DespawnLocked(PetCompanion companion)
    {
        _distraction.EndLocked(companion, Entity.Null);
        _identities.Remove(companion.Body.NetworkId);
        _simulation.DespawnEntity(companion.Body.Entity);
        companion.Body.Leave();
        companion.Aim.Disengage();
        companion.News.DropHint();
        companion.News.Stir();
    }

    /// <summary>Takes the pet of an owner who leaves the world with them.</summary>
    public void RemoveLocked(PlayerState owner)
    {
        if (owner.Companion.Body.IsOut)
        {
            this.DespawnLocked(owner.Companion);
        }
    }
}
