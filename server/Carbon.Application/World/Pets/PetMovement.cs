// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets;

/// <summary>
/// Moves a pet to its target or to its owner's heel, and brings it along when it falls far behind. Call under the world lock.
/// </summary>
internal sealed class PetMovement
{
    private readonly WorldSimulation _simulation;

    public PetMovement(WorldSimulation simulation) => _simulation = simulation;

    /// <summary>Steers the pet for this tick.</summary>
    /// <returns>How far it still was from where it goes.</returns>
    public float MoveLocked(Entity pet, Vector2 ownerPosition, Entity target)
    {
        Vector2 position = _simulation.Entities.GetTransform(pet).Position;
        Vector2 goal = target.IsValid ? _simulation.Entities.GetTransform(target).Position : ownerPosition + PetHabits.Heel;
        Vector2 to = goal - position;
        float distance = to.Length();
        float enough = target.IsValid ? PetHabits.BiteReachPixels - PetHabits.BiteClosingPixels : PetHabits.HeelSlackPixels;
        Vector2 velocity = Vector2.Zero;
        if (Vector2.DistanceSquared(ownerPosition, position) > PetHabits.TeleportPixels * PetHabits.TeleportPixels)
        {
            _simulation.EnqueueCommand(SimulationCommand.Teleport(pet, ownerPosition));
        }
        else if (distance > enough)
        {
            velocity = to / distance * MathF.Min(PetHabits.MaxSpeed, distance * PetHabits.SpeedPerPixel);
        }

        ref Velocity2D current = ref _simulation.Entities.GetVelocity(pet);
        if (current.Linear != velocity)
        {
            current.Linear = velocity;
            _simulation.MarkDirty(pet, EntityDirtyMask.Velocity);
        }

        return distance;
    }
}
