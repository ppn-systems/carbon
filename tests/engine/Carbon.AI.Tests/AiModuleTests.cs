// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Navigation;
using Carbon.AI.Systems;
using Carbon.AI.Threat;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.AI.Tests;

public sealed class AiModuleTests
{
    [Fact]
    public void ThreatTable_SelectHighestThreatTarget_PrunesDeadAndReturnsTopTarget()
    {
        EntityRegistry entities = new(16);
        Entity low = entities.CreateEntity();
        Entity high = entities.CreateEntity();
        entities.SetHealth(high, new HealthComponent(0f, 100f)); // Already dead

        ThreatTable table = new();
        table.AddThreat(low, 25f);
        table.AddThreat(high, 100f);

        table.SelectHighestThreatTarget(entities).Should().Be(low);
        table.Count.Should().Be(1);
    }

    [Fact]
    public void ThreatTable_UntargetableEntity_IsPassedOverAndForgotten()
    {
        EntityRegistry entities = new(16);
        Entity shielded = entities.CreateEntity();
        Entity other = entities.CreateEntity();
        entities.SetComponent(shielded, default(UntargetableComponent));
        ThreatTable table = new();
        table.AddThreat(shielded, 100f);
        table.AddThreat(other, 25f);

        table.SelectHighestThreatTarget(entities).Should().Be(other);
    }

    [Fact]
    public void ThreatTable_SelectTarget_AppliesSwitchMarginAndTauntWindow()
    {
        EntityRegistry entities = new(16);
        Entity tank = entities.CreateEntity();
        Entity dps = entities.CreateEntity();
        ThreatTable table = new();
        table.AddThreat(tank, 100f);
        table.AddThreat(dps, 105f);

        table.SelectTarget(entities, tank, switchMargin: 1.1f, tick: 0).Should().Be(tank, "105 is within the 10% margin");
        table.SelectTarget(entities, Entity.Null, switchMargin: 1.1f, tick: 0).Should().Be(dps, "without a current target the leader wins");

        table.AddThreat(dps, 10f);
        table.SelectTarget(entities, tank, switchMargin: 1.1f, tick: 0).Should().Be(dps, "115 beats 110");

        table.Taunt(tank, untilTick: 10);
        table.GetThreat(tank).Should().BeGreaterThanOrEqualTo(table.GetThreat(dps), "a taunt lifts the taunter to the top of the table");
        table.AddThreat(dps, 1000f);
        table.SelectTarget(entities, dps, switchMargin: 1.1f, tick: 5).Should().Be(tank, "the taunt is active");
        table.SelectTarget(entities, tank, switchMargin: 1.1f, tick: 10).Should().Be(dps, "the taunt expired");
    }

    [Fact]
    public void PathWaypointBuffer_WithGridPathfinder_SteersAroundWall()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        (int sx, int sy) = world.SpawnTile;
        _ = world.Buildings.TryPlaceStructure(sx + 1, sy, StructureKind.StoneWall, BiomeKind.LushPlains, false, out _);

        GridPathfinder pathfinder = new(512);
        PathWaypointBuffer waypoints = new(64);
        Vector2 startPos = new((sx + 0.5f) * 32f, (sy + 0.5f) * 32f);
        Vector2 goalPos = new((sx + 2.5f) * 32f, (sy + 0.5f) * 32f);

        PathSearchStatus status = waypoints.TryComputePath(pathfinder, world.NavGrid, startPos, goalPos, 32f);
        status.Should().Be(PathSearchStatus.Found);
        waypoints.HasPath.Should().BeTrue();

        waypoints.TryGetSteeringDirection(startPos, 32f, arrivalRadius: 4f, out Vector2 dir).Should().BeTrue();
        dir.Length().Should().BeApproximately(1f, 0.001f);
    }

    [Fact]
    public void AiBehaviorSystem_CrowdBeyondTheAggroScratch_TargetsTheNearestPlayer()
    {
        // HP-11: 160 players ring the mob inside its aggro radius, more than its 64 aggro candidates; the nearest is the
        // last spawned, so a scratch filled in grid order would leave it out.
        WorldSimulation world = new(tickRate: 20);
        world.RegisterSystem(new AiBehaviorSystem());
        for (int i = 0; i < 160; i++)
        {
            float angle = i * (MathF.Tau / 160f);
            Entity far = world.SpawnEntity(new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 70f, radius: 2f);
            world.Entities.SetCollider(far, new Collider2D(ColliderKind.Circle, Radius: 2f, Layer: 2));
            world.Entities.SetHealth(far, new HealthComponent(100f, 100f));
        }

        Entity nearest = world.SpawnEntity(new Vector2(30f, 0f), radius: 2f);
        world.Entities.SetCollider(nearest, new Collider2D(ColliderKind.Circle, Radius: 2f, Layer: 2));
        world.Entities.SetHealth(nearest, new HealthComponent(100f, 100f));

        Entity mob = world.SpawnEntity(Vector2.Zero, radius: 5f);
        world.Entities.SetCollider(mob, new Collider2D(ColliderKind.Circle, Radius: 5f, Layer: 4));
        world.Entities.SetVelocity(mob, new Velocity2D(0f, 0f));
        world.Entities.SetHealth(mob, new HealthComponent(100f, 100f));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            State: AiState.Idle,
            HomePosition: Vector2.Zero,
            AggroRadius: 80f,
            AttackRange: 18f,
            LeashRadius: 300f,
            MoveSpeed: 100f,
            TargetLayerMask: 2,
            AttackCooldownTicks: 5));

        _ = world.Update(0.05);

        world.Entities.GetComponent<AiBrainComponent>(mob).TargetEntity.Should().Be(nearest);
    }

    [Fact]
    public void AiBehaviorSystem_AggroAttackAndLeashReturnHome_RestoresHealthAndResetsIdle()
    {
        WorldSimulation world = new(tickRate: 20);
        world.RegisterSystem(new AiBehaviorSystem());

        Entity player = world.SpawnEntity(new Vector2(60f, 0f), radius: 5f);
        world.Entities.SetCollider(player, new Collider2D(ColliderKind.Circle, Radius: 5f, Layer: 2));
        world.Entities.SetHealth(player, new HealthComponent(100f, 100f));

        Entity mob = world.SpawnEntity(new Vector2(0f, 0f), radius: 5f);
        world.Entities.SetCollider(mob, new Collider2D(ColliderKind.Circle, Radius: 5f, Layer: 4));
        world.Entities.SetVelocity(mob, new Velocity2D(0f, 0f));
        world.Entities.SetHealth(mob, new HealthComponent(40f, 100f));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            State: AiState.Idle,
            HomePosition: Vector2.Zero,
            AggroRadius: 80f,
            AttackRange: 18f,
            LeashRadius: 90f,
            MoveSpeed: 100f,
            TargetLayerMask: 2,
            AttackCooldownTicks: 5));

        // 1. Idle -> Chase
        _ = world.Update(0.05);
        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.Chase);
        world.Entities.GetComponent<AiBrainComponent>(mob).TargetEntity.Should().Be(player);

        // 2. Chase -> Attack range -> Attack event
        int attackReadyEvents = 0;
        for (int i = 0; i < 15; i++)
        {
            _ = world.Update(0.05);
            attackReadyEvents += world.ReadEvents<AiAttackReadyEvent>().Length;
        }

        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.Attack);
        attackReadyEvents.Should().BeGreaterThanOrEqualTo(1);

        // 3. Kite mob past LeashRadius -> ReturnHome -> arrives home and heals back to 100
        world.EnqueueCommand(SimulationCommand.Teleport(mob, new Vector2(120f, 40f)));
        _ = world.Update(0.05);
        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.ReturnHome);

        // Move player outside home aggro radius so mob remains Idle after resetting at home
        world.EnqueueCommand(SimulationCommand.Teleport(player, new Vector2(250f, 0f)));
        for (int i = 0; i < 35; i++)
        {
            _ = world.Update(0.05);
        }

        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.Idle);
        world.Entities.GetHealth(mob).Current.Should().BeApproximately(100f, 0.001f);
    }

    [Fact]
    public void AiBehaviorSystem_UntargetablePlayerInAggroRange_IsNotChasedUntilTheMarkIsGone()
    {
        WorldSimulation world = new(tickRate: 20);
        world.RegisterSystem(new AiBehaviorSystem());
        Entity mob = world.SpawnEntity(new Vector2(48f, 48f), radius: 8f);
        world.Entities.SetVelocity(mob, new Velocity2D(0f, 0f));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            AiState.Idle,
            HomePosition: new Vector2(48f, 48f),
            AggroRadius: 120f,
            AttackRange: 20f,
            LeashRadius: 200f,
            MoveSpeed: 60f,
            TargetLayerMask: 2));
        Entity player = world.SpawnEntity(new Vector2(112f, 48f), radius: 8f);
        world.Entities.SetCollider(player, Collider2D.CreateCircle(8f) with { Layer = 2 });
        world.Entities.SetComponent(player, default(UntargetableComponent));

        for (int i = 0; i < 10; i++)
        {
            _ = world.Update(0.05);
        }

        world.Entities.GetComponent<AiBrainComponent>(mob).TargetEntity.Should().NotBe(player);

        _ = world.Entities.RemoveComponent<UntargetableComponent>(player);
        for (int i = 0; i < 10; i++)
        {
            _ = world.Update(0.05);
        }

        world.Entities.GetComponent<AiBrainComponent>(mob).TargetEntity.Should().Be(player);
    }

    [Fact]
    public void AiBehaviorSystem_LineOfSightBlockedAndThreatOverrideAndPatrol_BehaveCorrectly()
    {
        TileObstacleGrid grid = new(width: 8, height: 8, tileSize: 32f);
        grid.SetSolid(2, 1, true); // Wall separating X=48 and X=112 at Y=48

        WorldSimulation world = new(tickRate: 20)
        {
            WorldPhysics = grid
        };
        world.RegisterSystem(new AiBehaviorSystem());

        Entity mob = world.SpawnEntity(new Vector2(48f, 48f), radius: 8f);
        world.Entities.SetVelocity(mob, new Velocity2D(0f, 0f));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            AiState.Patrol,
            HomePosition: new Vector2(48f, 48f),
            AggroRadius: 120f,
            AttackRange: 20f,
            LeashRadius: 200f,
            MoveSpeed: 60f,
            TargetLayerMask: 2,
            PatrolRadius: 30f));

        Entity hiddenPlayer = world.SpawnEntity(new Vector2(112f, 48f), radius: 8f);
        world.Entities.SetCollider(hiddenPlayer, Collider2D.CreateCircle(8f) with { Layer = 2 });

        // Blocked by wall: remains in Patrol and selects deterministic patrol waypoint
        _ = world.Update(0.05);
        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.Patrol);
        world.Entities.GetComponent<AiBrainComponent>(mob).PatrolDestination.Should().NotBe(default(Vector2));

        // Inject threat from hiddenPlayer -> ThreatTable overrides LoS and triggers Chase
        ThreatTable threat = world.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(mob, static () => new ThreatTable());
        threat.AddThreat(hiddenPlayer, 100f);

        _ = world.Update(0.05);
        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.Chase);
        world.Entities.GetComponent<AiBrainComponent>(mob).TargetEntity.Should().Be(hiddenPlayer);
    }

    [Fact]
    public void AiBehaviorSystem_LandMonsterChasingAcrossSingleLevelCliff_TriggersJump()
    {
        CliffWalkabilityStub grid = new(cliffColumnX: 2, tileSize: 32f);
        WorldSimulation world = new(tickRate: 30);
        world.RegisterSystem(new AiBehaviorSystem(grid, tileSize: 32f));

        // Lowland monster at column 1 (x = 56, right before cliff at x = 64) chasing plateau target at column 3 (x = 112).
        Entity mob = world.SpawnEntity(new Vector2(56f, 48f), radius: 8f);
        world.Entities.SetVelocity(mob, new Velocity2D(0f, 0f));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            AiState.Chase,
            HomePosition: new Vector2(56f, 48f),
            AggroRadius: 160f,
            AttackRange: 20f,
            LeashRadius: 240f,
            MoveSpeed: 120f,
            TargetLayerMask: 2));

        Entity target = world.SpawnEntity(new Vector2(112f, 48f), radius: 8f);
        world.Entities.SetCollider(target, Collider2D.CreateCircle(8f) with { Layer = 2 });
        world.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(mob, static () => new ThreatTable()).AddThreat(target, 100f);

        _ = world.Update(1.0 / 30.0);

        TerrainMask.IsJumping(world.Entities.GetCollider(mob).Mask).Should().BeTrue("land monster must automatically jump to traverse +/-1 height cliffs");
        world.Entities.GetComponent<JumpComponent>(mob).IsAirborne.Should().BeTrue();
    }

    [Fact]
    public void IsMovementBlocked_StopsChasingEntityImmediately()
    {
        WorldSimulation world = new(tickRate: 30);
        AiBehaviorSystem ai = new() { IsMovementBlocked = static (_, _) => true };
        world.RegisterSystem(ai);

        Entity mob = world.SpawnEntity(Vector2.Zero, radius: 8f);
        world.Entities.SetVelocity(mob, new Velocity2D(new Vector2(80f, 0f)));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            AiState.Chase,
            HomePosition: Vector2.Zero,
            AggroRadius: 160f,
            AttackRange: 20f,
            LeashRadius: 240f,
            MoveSpeed: 120f,
            TargetLayerMask: 2));

        _ = world.Update(1.0 / 30.0);

        world.Entities.GetVelocity(mob).Linear.Should().Be(Vector2.Zero);
    }

    [Fact]
    public void ReturnHome_WhileWalkingHome_RegainsOneEighthOfMaxHealthPerSecond()
    {
        WorldSimulation world = new(tickRate: 30);
        world.RegisterSystem(new AiBehaviorSystem());

        Entity mob = world.SpawnEntity(new Vector2(1000f, 0f), radius: 8f);
        world.Entities.SetHealth(mob, new HealthComponent(20f, 100f));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            AiState.ReturnHome,
            HomePosition: Vector2.Zero,
            AggroRadius: 160f,
            AttackRange: 20f,
            LeashRadius: 240f,
            MoveSpeed: 120f,
            LastProgressPosition: new Vector2(1000f, 0f)));

        for (int i = 0; i < 30; i++)
        {
            _ = world.Update(1.0 / 30.0);
        }

        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.ReturnHome, "home is still far away");
        world.Entities.GetHealth(mob).Current.Should().BeApproximately(32.5f, 0.5f, "a leashed monster regains 12.5% of max health per second, so running away no longer resets the fight");
    }

    [Fact]
    public void ReturnHome_WhenStuckFor120Ticks_ResetsToHomeAndHeals()
    {
        WorldSimulation world = new(tickRate: 30);
        world.RegisterSystem(new AiBehaviorSystem());

        Entity mob = world.SpawnEntity(new Vector2(100f, 0f), radius: 8f);
        world.Entities.SetHealth(mob, new HealthComponent(20f, 100f));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            AiState.ReturnHome,
            HomePosition: Vector2.Zero,
            AggroRadius: 160f,
            AttackRange: 20f,
            LeashRadius: 240f,
            MoveSpeed: 120f,
            LastProgressPosition: new Vector2(100f, 0f),
            StuckTicks: 120));

        _ = world.Update(1.0 / 30.0);

        world.Entities.GetTransform(mob).Position.Should().Be(Vector2.Zero);
        world.Entities.GetHealth(mob).Current.Should().Be(100f);
        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.Idle);
    }

    private sealed class CliffWalkabilityStub(int cliffColumnX, float tileSize) : Carbon.Maps.Navigation.ITileWalkabilityGrid
    {
        private bool _allowCliffs;

        public float GetMoveCost(int worldTileX, int worldTileY) => 1f;

        public bool IsWalkable(int worldTileX, int worldTileY) => true;

        public byte GetHeightLevel(int worldTileX, int worldTileY) =>
            worldTileX >= cliffColumnX ? (byte)1 : (byte)0;

        public bool CanTraverse(int fromX, int fromY, int toX, int toY)
        {
            _ = tileSize;
            byte h1 = this.GetHeightLevel(fromX, fromY);
            byte h2 = this.GetHeightLevel(toX, toY);
            return h1 == h2 || (_allowCliffs && Math.Abs(h1 - h2) <= 1);
        }

        public Carbon.Maps.Navigation.ITileWalkabilityGrid ForTerrainMask(uint terrainMask)
        {
            if (TerrainMask.IsJumping(terrainMask))
            {
                return new CliffWalkabilityStub(cliffColumnX, tileSize) { _allowCliffs = true };
            }

            return this;
        }
    }
}
