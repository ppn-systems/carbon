// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.States;
using Carbon.AI.Steering;
using Carbon.AI.Threat;
using Carbon.Maps.Navigation;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;

namespace Carbon.AI.Systems;

/// <summary>
/// Deterministic finite-state machine behavior system driving <see cref="AiBrainComponent"/> entities through
/// <c>Idle / Patrol -> Chase -> Attack -> ReturnHome (Leash)</c> plus <c>Flee</c>. Integrates <see cref="ThreatTable"/> aggro
/// with switch hysteresis and taunts, line-of-sight <see cref="WorldSimulation.Raycast"/> checks, and budgeted
/// <see cref="Navigation.PathWaypointBuffer"/> navigation (at most <see cref="MaxPathSearchesPerTick"/> A* searches per tick).
/// Optional <see cref="AiTacticsComponent"/> data adds pack assist, fleeing, give-up timers, surround slots, and night
/// aggression. Executes during <see cref="SimulationPhase.PreUpdate"/>. Zero-allocation in steady state.
/// </summary>
public sealed class AiBehaviorSystem : ISimulationSystem
{
    private const int MaxAggroCandidates = 64;
    private const int MaxSeparationNeighbors = 16;

    /// <summary>An unwatched actor that may slow down thinks once in this many ticks (ADR-112 D2).</summary>
    public const int UnwatchedThinkIntervalTicks = 4;

    private static readonly AiTacticsComponent s_noTactics = new(PackId: 0);

    private readonly ITileWalkabilityGrid? _walkabilityGrid;
    private readonly AiStateMachine _stateMachine;
    private readonly AiWatchers _watchers = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="AiBehaviorSystem"/> class with direct line-of-sight steering.
    /// </summary>
    public AiBehaviorSystem()
        : this(null, 32f)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AiBehaviorSystem"/> class with optional tile-grid A* pathfinding
    /// around walls when line of sight is blocked.
    /// </summary>
    /// <param name="walkabilityGrid">Navigation walkability grid for A* detour pathing.</param>
    /// <param name="tileSize">World dimension of a single navigation tile.</param>
    /// <param name="separationLayerMask">Collider layer bitmask used for crowd separation queries.</param>
    public AiBehaviorSystem(ITileWalkabilityGrid? walkabilityGrid, float tileSize = 32f, uint separationLayerMask = uint.MaxValue)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tileSize);
        _walkabilityGrid = walkabilityGrid;
        _stateMachine = Compose(tileSize, separationLayerMask);
    }

    private static AiStateMachine Compose(float tileSize, uint separationLayerMask)
    {
        AiSight sight = new(tileSize);
        PathFollower paths = new(tileSize);
        AiLocomotion locomotion = new(new CliffJump(tileSize));
        AiTargetSelector targets = new(sight);
        Lookout lookout = new(targets, locomotion);
        FleeOnset flee = new();
        return new AiStateMachine(
            new IdleState(lookout),
            new PatrolState(lookout, locomotion, new PatrolSteering(sight, tileSize)),
            new ChaseState(targets, sight, new ChaseSteering(paths, new CrowdSeparation(separationLayerMask)), locomotion, flee),
            new AttackState(targets, sight, flee),
            new FleeState(locomotion),
            new ReturnHomeState(sight, paths, locomotion));
    }

    /// <inheritdoc/>
    public SimulationPhase Phase => SimulationPhase.PreUpdate;

    /// <summary>
    /// Gets or sets the CPU budget: the maximum number of A* searches run per tick across all actors. Actors over budget
    /// keep their previous path (or steer directly) and retry on the next tick, so searches are time-sliced.
    /// </summary>
    public int MaxPathSearchesPerTick { get; set; } = 8;

    /// <summary>Gets or sets the node expansion cap of a single A* search.</summary>
    public int MaxPathNodesPerSearch { get; set; } = 768;

    /// <summary>Gets the number of A* searches run during the last tick.</summary>
    public int PathSearchesLastTick { get; private set; }

    /// <summary>Gets the number of A* searches postponed by the per-tick budget during the last tick.</summary>
    public int PathSearchesDeferredLastTick { get; private set; }

    /// <summary>
    /// Gets or sets an optional predicate returning <see langword="true"/> when an entity's movement is blocked by
    /// crowd control (e.g. Stunned/Rooted), freezing AI steering across all states.
    /// </summary>
    public Func<EntityRegistry, Entity, bool>? IsMovementBlocked { get; set; }

    /// <summary>
    /// Gets or sets an optional callback telling that an actor is winding up a strike, which keeps it in
    /// <see cref="AiState.Attack"/>. The host that adds the attack system sets it.
    /// </summary>
    public Func<EntityRegistry, Entity, bool>? IsWindingUp { get; set; }

    /// <summary>
    /// Gets or sets an optional status movement speed multiplier callback (1 = normal, &gt; 1 haste, &lt; 1 slow).
    /// </summary>
    public Func<EntityRegistry, Entity, float>? GetMoveSpeedScale { get; set; }

    /// <summary>
    /// Gets or sets an optional callback invoked when an actor transitions into <see cref="AiState.Flee"/>.
    /// </summary>
    public Action<WorldSimulation, Entity>? OnFleeStarted { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether it is night. The host sets it from its authoritative clock; at night
    /// <see cref="AiTacticsComponent.NightAggroMultiplier"/> and <see cref="AiTacticsComponent.NightLeashMultiplier"/> apply.
    /// </summary>
    public bool IsNight { get; set; }

    /// <summary>
    /// Gets or sets an additional nocturnal aggro/leash multiplier (for example during Blood Moon events, ADR-068).
    /// </summary>
    public float NightAggroBonusMultiplier { get; set; } = 1f;

    /// <summary>
    /// Gets or sets an optional multiplier on how far an actor at a position notices a new target, such as rain
    /// (ADR-091 D3). It does not change the leash or a chase already running.
    /// </summary>
    public Func<Vector2, float>? GetDetectionScale { get; set; }

    /// <summary>
    /// Gets or sets how near a watcher must stand for an actor to think every tick. An actor with
    /// <see cref="AiBrainComponent.SlowsWhenUnwatched"/> and no watcher that near, no target, no threat, full health and
    /// nothing to march or return to thinks every <see cref="UnwatchedThinkIntervalTicks"/> ticks (ADR-112). Zero, the
    /// default, keeps every actor on every tick.
    /// </summary>
    public float WatchRadius { get; set; }

    /// <summary>Forgets the watchers of the last tick. The host calls it, then <see cref="AddWatcher"/>, before each tick.</summary>
    public void ClearWatchers() => _watchers.Clear();

    /// <summary>Adds the position of someone who can see actors, such as a living player.</summary>
    public void AddWatcher(Vector2 position) => _watchers.Add(position);

    /// <inheritdoc/>
    public void Update(WorldSimulation world, FixedTickArgs tick)
    {
        ArgumentNullException.ThrowIfNull(world);

        AiPathBudget budget = new(this.MaxPathSearchesPerTick, this.MaxPathNodesPerSearch);
        EntityRegistry entities = world.Entities;
        ComponentPool<AiBrainComponent> pool = entities.GetPool<AiBrainComponent>();
        ReadOnlySpan<int> slots = pool.EntitySlots;
        Span<AiBrainComponent> brains = pool.AsSpan();
        IWorldPhysics2D? physics = world.WorldPhysics;
        EntityAttachmentStore<ThreatTable> threatStore = entities.GetAttachmentStore<ThreatTable>();
        Span<Entity> aggroScratch = stackalloc Entity[MaxAggroCandidates];
        Span<Entity> neighborScratch = stackalloc Entity[MaxSeparationNeighbors];
        ComponentPool<Dormant> resting = entities.GetPool<Dormant>();

        for (int i = 0; i < slots.Length; i++)
        {
            Entity aiEntity = entities.GetEntity(slots[i]);
            if (!aiEntity.IsValid || resting.Has(slots[i]) || !entities.HasTransform(aiEntity))
            {
                continue;
            }

            ref AiBrainComponent brain = ref brains[i];
            if (this.IsMovementBlocked is { } blocked && blocked(entities, aiEntity))
            {
                AiLocomotion.Stop(world, aiEntity);
                continue;
            }

            uint elapsedTicks = 1;
            if (this.MayThinkLessOften(entities, threatStore, aiEntity, in brain))
            {
                // Actors take turns by entity id, so each tick runs about the same number of them.
                if ((tick.TickIndex + (ulong)aiEntity.Id) % UnwatchedThinkIntervalTicks != 0)
                {
                    continue;
                }

                elapsedTicks = UnwatchedThinkIntervalTicks;
            }

            AiActorTerrain terrain = AiActorTerrain.Resolve(entities, aiEntity, _walkabilityGrid);
            AiTacticsComponent tactics = entities.TryGetComponent(aiEntity, out AiTacticsComponent t) ? t : s_noTactics;

            Vector2 position = entities.GetTransform(aiEntity).Position;
            float nightBonus = this.IsNight && this.NightAggroBonusMultiplier > 1f ? this.NightAggroBonusMultiplier : 1f;
            float leashRadius = brain.LeashRadius *
                ((this.IsNight && tactics.NightLeashMultiplier > 0f ? tactics.NightLeashMultiplier : 1f) * nightBonus);
            AiStepContext context = new()
            {
                World = world,
                Entities = entities,
                Physics = physics,
                Entity = aiEntity,
                Position = position,
                EntityRadius = entities.HasCollider(aiEntity) ? entities.GetCollider(aiEntity).Radius : 7f,
                Terrain = ref terrain,
                Tactics = ref tactics,
                AggroMultiplier = (this.IsNight && tactics.NightAggroMultiplier > 0f ? tactics.NightAggroMultiplier : 1f) * nightBonus,
                DetectionScale = this.GetDetectionScale is { } detection ? detection(position) : 1f,
                LeashRadiusSquared = leashRadius * leashRadius,
                StatusSpeedScale = this.GetMoveSpeedScale is { } speedScale ? MathF.Max(0f, speedScale(entities, aiEntity)) : 1f,
                TickIndex = tick.TickIndex,
                DeltaTime = tick.DeltaTime * elapsedTicks,
                ElapsedTicks = elapsedTicks,
                AggroScratch = aggroScratch,
                NeighborScratch = neighborScratch,
                Budget = ref budget,
                OnFleeStarted = this.OnFleeStarted,
                IsWindingUp = this.IsWindingUp is { } windingUp && windingUp(entities, aiEntity),
            };
            _stateMachine.Step(in context, ref brain);
        }

        this.PathSearchesLastTick = budget.SearchesUsed;
        this.PathSearchesDeferredLastTick = budget.SearchesDeferred;
    }

    // Read from this tick's state alone, so the rate changes in the tick someone comes near or the actor is hurt.
    private bool MayThinkLessOften(
        EntityRegistry entities,
        EntityAttachmentStore<ThreatTable> threatStore,
        Entity aiEntity,
        in AiBrainComponent brain)
    {
        if (this.WatchRadius <= 0f ||
            !brain.SlowsWhenUnwatched ||
            brain.Marches ||
            brain.State is not (AiState.Idle or AiState.Patrol) ||
            brain.TargetEntity.IsValid ||
            (threatStore.TryGet(aiEntity, out ThreatTable? threats) && threats.Count > 0))
        {
            return false;
        }

        if (entities.HasHealth(aiEntity))
        {
            HealthComponent health = entities.GetHealth(aiEntity);
            if (health.Current < health.Max)
            {
                return false;
            }
        }

        return !_watchers.AnyWithin(entities.GetTransform(aiEntity).Position, this.WatchRadius);
    }
}
