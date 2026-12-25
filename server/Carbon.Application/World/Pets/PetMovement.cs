// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Creatures.Pets;
using Carbon.Maps.Streaming;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Navigation;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets;

/// <summary>
/// Moves a pet to its target, to its owner's heel or for a moment ahead of them, and brings it along when it falls far
/// behind. Call under the world lock.
/// </summary>
internal sealed class PetMovement
{
    // Under this an owner is taken to stand: pixels per second, squared.
    private const float WalkingSpeedSquared = 100f;

    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunks;
    private readonly ushort _tickRate;

    public PetMovement(WorldSimulation simulation, ChunkWorld2D chunks, ushort tickRate)
    {
        _simulation = simulation;
        _chunks = chunks;
        _tickRate = tickRate;
    }

    /// <summary>Steers the pet for this tick.</summary>
    /// <returns>How far it still was from where it goes.</returns>
    public float MoveLocked(PetCompanion companion, Entity owner, Entity target, ulong tick)
    {
        Entity pet = companion.Body.Entity;
        Vector2 ownerPosition = _simulation.Entities.GetTransform(owner).Position;
        Vector2 position = _simulation.Entities.GetTransform(pet).Position;
        Vector2 walk = _simulation.Entities.GetVelocity(owner).Linear;
        companion.OwnerWalkedTicks = walk.LengthSquared() > WalkingSpeedSquared ? companion.OwnerWalkedTicks + 1U : 0U;

        bool runsAhead = false;
        Vector2 goal = target.IsValid
            ? _simulation.Entities.GetTransform(target).Position
            : this.Following(companion, ownerPosition, position, walk, tick, out runsAhead);
        Vector2 to = goal - position;
        float distance = to.Length();
        float enough = target.IsValid ? PetHabits.BiteReachPixels - PetHabits.BiteClosingPixels : PetHabits.HeelSlackPixels;
        Vector2 velocity = Vector2.Zero;
        if (Vector2.DistanceSquared(ownerPosition, position) > PetHabits.TeleportPixels * PetHabits.TeleportPixels)
        {
            _simulation.EnqueueCommand(SimulationCommand.Teleport(pet, ownerPosition));
        }
        else if (runsAhead)
        {
            // It keeps its owner's pace on top of the way still to go, or it would trail where it means to be.
            velocity = Capped((to * PetHabits.SpeedPerPixel) + walk);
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

    private static Vector2 Capped(Vector2 velocity) =>
        velocity.LengthSquared() > PetHabits.DashMaxSpeed * PetHabits.DashMaxSpeed ? Vector2.Normalize(velocity) * PetHabits.DashMaxSpeed : velocity;

    // At the heel; ahead of a walking owner when the rule says so and the ground there lets it.
    private Vector2 Following(PetCompanion companion, Vector2 owner, Vector2 pet, Vector2 walk, ulong tick, out bool runsAhead)
    {
        runsAhead = false;
        float ahead = companion.OwnerWalkedTicks == 0U
            ? 0f
            : PetDash.Ahead(companion.Body.NetworkId, tick, companion.OwnerWalkedTicks, _tickRate);
        if (ahead > 0f)
        {
            Vector2 goal = owner + (Vector2.Normalize(walk) * ahead);
            if (this.IsOpenGround(owner, goal) && this.IsOpenGround(pet, goal))
            {
                runsAhead = true;
                return goal;
            }
        }

        return owner + PetHabits.Heel;
    }

    // Whether a pet may run straight from one point to the other: nothing blocks, no ledge, no water it would swim.
    private bool IsOpenGround(Vector2 from, Vector2 to)
    {
        float tile = _chunks.TileSize;
        TileWalkabilityGrid grid = _chunks.NavGrid;
        int steps = (int)MathF.Ceiling(Vector2.Distance(from, to) / (tile * 0.25f));
        (int x, int y) = ((int)MathF.Floor(from.X / tile), (int)MathF.Floor(from.Y / tile));
        for (int i = 1; i <= steps; i++)
        {
            Vector2 at = Vector2.Lerp(from, to, i / (float)steps);
            (int nextX, int nextY) = ((int)MathF.Floor(at.X / tile), (int)MathF.Floor(at.Y / tile));
            if (nextX == x && nextY == y)
            {
                continue;
            }

            if (!grid.CanTraverse(x, y, nextX, nextY) ||
                WaterRules.SwimStateOf(_chunks.GetWaterTierAt(at)) is not (SwimState.Walking or SwimState.Wading))
            {
                return false;
            }

            (x, y) = (nextX, nextY);
        }

        return true;
    }
}
