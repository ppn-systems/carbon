// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.AI.Components;

/// <summary>
/// Unmanaged ECS component holding autonomous NPC / monster state-machine configuration and runtime target state.
/// </summary>
/// <param name="State">Current finite-state machine state.</param>
/// <param name="HomePosition">Spawn / tether anchor position in world coordinates.</param>
/// <param name="AggroRadius">Target detection radius around current position.</param>
/// <param name="AttackRange">Range at which the actor stops chasing and enters <see cref="AiState.Attack"/>.</param>
/// <param name="LeashRadius">Maximum distance from <paramref name="HomePosition"/> before leashing back.</param>
/// <param name="MoveSpeed">Base movement speed in world units per second.</param>
/// <param name="TargetEntity">Currently pursued or attacked entity handle.</param>
/// <param name="TargetLayerMask">Collider layer mask used when scanning for valid targets.</param>
/// <param name="PatrolRadius">Maximum patrol wander radius around <paramref name="HomePosition"/> when idle patrolling.</param>
/// <param name="PatrolDestination">Active patrol destination in world coordinates.</param>
/// <param name="PatrolWaitTicks">Remaining ticks to pause before selecting or moving to the next patrol waypoint.</param>
/// <param name="RepathCooldownTicks">Ticks remaining before recomputing A* pathfinding around obstacles.</param>
/// <param name="ChaseTicks">Consecutive ticks spent chasing without reaching attack range (drives <see cref="AiTacticsComponent.GiveUpTicks"/>).</param>
/// <param name="FleeRemainingTicks">Remaining ticks of the current <see cref="AiState.Flee"/> episode.</param>
/// <param name="HasFled">Whether the actor already fled during the current engagement (reset when it gets home).</param>
/// <param name="LastProgressPosition">Last world position where the actor made measurable movement progress.</param>
/// <param name="StuckTicks">Consecutive ticks spent without making movement progress while chasing or returning home.</param>
/// <param name="UnstuckStrafeSign">Perpendicular unstuck steering direction (<c>-1</c> or <c>+1</c>) used when wedged.</param>
/// <param name="Marches">With nobody to fight it walks on to <paramref name="HomePosition"/> and never walks home healing (ADR-096).</param>
/// <param name="SlowsWhenUnwatched">May think less often while nobody is near (ADR-112); off for bosses, arena, battle and guard actors.</param>
/// <param name="ArrivalTicks">Ticks left of an <see cref="AiState.Arriving"/> episode (ADR-134), or of showing itself out of <see cref="AiState.Hidden"/>.</param>
/// <param name="Pause">How long it rests at a patrol waypoint.</param>
public readonly record struct AiBrainComponent(
    AiState State,
    Vector2 HomePosition,
    float AggroRadius,
    float AttackRange,
    float LeashRadius,
    float MoveSpeed,
    Entity TargetEntity = default,
    uint TargetLayerMask = uint.MaxValue,
    float PatrolRadius = 0f,
    Vector2 PatrolDestination = default,
    uint PatrolWaitTicks = 0,
    uint RepathCooldownTicks = 0,
    uint ChaseTicks = 0,
    uint FleeRemainingTicks = 0,
    bool HasFled = false,
    Vector2 LastProgressPosition = default,
    ushort StuckTicks = 0,
    sbyte UnstuckStrafeSign = 0,
    bool Marches = false,
    bool SlowsWhenUnwatched = false,
    uint ArrivalTicks = 0,
    PatrolPause Pause = default);
