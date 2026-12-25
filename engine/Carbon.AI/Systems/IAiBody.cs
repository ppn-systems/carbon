// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.AI.Systems;

/// <summary>What an actor's body lets its mind do. Whoever gives actors a body implements it.</summary>
public interface IAiBody
{
    /// <summary>Gets whether the body cannot move, such as when stunned or rooted.</summary>
    bool IsHeld(EntityRegistry entities, Entity actor);

    /// <summary>Gets whether a strike is winding up, which keeps the actor in <see cref="Components.AiState.Attack"/>.</summary>
    bool IsWindingUp(EntityRegistry entities, Entity actor);

    /// <summary>Gets what the body does to its speed (1 = normal, above haste, below slow).</summary>
    float MoveSpeedScale(EntityRegistry entities, Entity actor);

    /// <summary>The actor has just started to flee.</summary>
    void StartFleeing(WorldSimulation world, Entity actor);
}
