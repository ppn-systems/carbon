// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.AI.Systems;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.AI.Tests;

/// <summary>A body that lets its mind do everything, unless a test says otherwise.</summary>
internal sealed class TestAiBody : IAiBody
{
    public Func<Entity, bool> Held { get; init; } = static _ => false;

    public Func<Entity, bool> WindingUp { get; init; } = static _ => false;

    public Func<Entity, float> SpeedScale { get; init; } = static _ => 1f;

    public Action<Entity> Fled { get; init; } = static _ => { };

    public bool IsHeld(EntityRegistry entities, Entity actor) => this.Held(actor);

    public bool IsWindingUp(EntityRegistry entities, Entity actor) => this.WindingUp(actor);

    public float MoveSpeedScale(EntityRegistry entities, Entity actor) => this.SpeedScale(actor);

    public void StartFleeing(WorldSimulation world, Entity actor) => this.Fled(actor);
}
