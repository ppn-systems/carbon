// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;

namespace Carbon.Creatures.Fighting;

/// <summary>One monster in a fight as it stands this tick.</summary>
internal readonly record struct Fighter
{
    public required Entity Entity { get; init; }

    public required MonsterComponent Monster { get; init; }

    public required MonsterDefinition Definition { get; init; }

    public required Entity Target { get; init; }

    public required uint TargetLayerMask { get; init; }

    public required Vector2 Position { get; init; }

    public required Vector2 TargetPosition { get; init; }

    public required float Distance { get; init; }

    /// <summary>Gets the unit way to the target; zero when on top of it.</summary>
    public required Vector2 Direction { get; init; }

    /// <summary>Gets the pace after ground, statuses and a boss's rage.</summary>
    public required float Speed { get; init; }

    /// <summary>Gets what statuses and a boss's rage do to a blow.</summary>
    public required float DamageScale { get; init; }

    public required float HealthFraction { get; init; }

    /// <summary>Gets the side it circles to, +1 or -1.</summary>
    public required float Side { get; init; }

    public required uint TerrainMask { get; init; }

    public required IWorldPhysics2D? Physics { get; init; }

    public MonsterBehaviorDefinition Behavior => this.Definition.Behavior;
}
