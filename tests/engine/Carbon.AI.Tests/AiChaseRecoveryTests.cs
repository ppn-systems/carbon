// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Navigation;
using Carbon.AI.Systems;
using Carbon.Maps.Navigation;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.AI.Tests;

/// <summary>A chase that gets nowhere: the monster walks home, and hopeless searches leave budget for the others.</summary>
public sealed class AiChaseRecoveryTests
{
    private const float Tile = 32f;

    [Fact]
    public void Chase_GivenUpBecauseStuck_WalksHomeWithoutTeleportingOrHealingFully()
    {
        WorldSimulation world = new(tickRate: 30);
        world.RegisterSystem(new AiBehaviorSystem(new TestAiBody()));
        Entity player = world.SpawnEntity(new Vector2(600f, 0f), radius: 5f);
        world.Entities.SetHealth(player, new HealthComponent(100f, 100f));
        Entity mob = world.SpawnEntity(new Vector2(200f, 0f), radius: 8f); // no velocity: it cannot move at all
        world.Entities.SetHealth(mob, new HealthComponent(50f, 100f));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            AiState.Chase, HomePosition: Vector2.Zero, AggroRadius: 80f, AttackRange: 18f, LeashRadius: 1000f, MoveSpeed: 100f,
            TargetEntity: player, LastProgressPosition: new Vector2(200f, 0f), StuckTicks: 159));

        _ = world.Update(1.0 / 30.0);
        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.ReturnHome, "the chase gives up");
        _ = world.Update(1.0 / 30.0);

        world.Entities.GetComponent<AiBrainComponent>(mob).State.Should().Be(AiState.ReturnHome);
        world.Entities.GetTransform(mob).Position.Should().Be(new Vector2(200f, 0f));
        world.Entities.GetHealth(mob).Current.Should().BeLessThan(51f, "it only regains health at the walking rate");
    }

    [Fact]
    public void Repath_EightUnreachableChasers_LeaveTheNinthItsPath()
    {
        Maze maze = new();
        Entity sealedOff = maze.SpawnPrey(30, 5);
        maze.Seal(30, 5);
        Entity behindAWall = maze.SpawnPrey(14, 20);
        maze.Wall(12, 17, 23);
        for (int i = 0; i < 8; i++)
        {
            _ = maze.SpawnChaser(20 + i, 10, sealedOff);
        }

        Entity last = maze.SpawnChaser(10, 20, behindAWall);
        maze.Step(30);

        maze.World.Entities.GetAttachmentStore<PathWaypointBuffer>().TryGet(last, out PathWaypointBuffer? path).Should().BeTrue();
        path!.HasPath.Should().BeTrue();
    }

    [Fact]
    public void Repath_StuckUnreachableChaser_WaitsTwoIntervalsAndIsForcedEvery35StuckTicks()
    {
        Maze maze = new();
        Entity prey = maze.SpawnPrey(30, 5);
        maze.Seal(30, 5);
        _ = maze.SpawnChaser(20, 5, prey, moves: false);

        List<int> searchTicks = [];
        for (int tick = 1; tick <= 110; tick++)
        {
            maze.Step(1);
            if (maze.Ai.PathSearchesLastTick > 0)
            {
                searchTicks.Add(tick);
            }
        }

        // Every 20 ticks, and at once on the ticks that find it stuck for 35, 70 and 105.
        searchTicks.Should().Equal(1, 21, 36, 56, 71, 91, 106);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Repath_TargetMovedSinceTheFailedSearch_SearchesAgainOnlyBeyondFourTiles(int tiles, bool searches)
    {
        Maze maze = new();
        Entity prey = maze.SpawnPrey(30, 5);
        maze.Seal(30, 5);
        maze.Seal(30, 5 + tiles);
        _ = maze.SpawnChaser(20, 5, prey, moves: false);
        maze.Step(1);
        maze.Step(1);
        maze.Ai.PathSearchesLastTick.Should().Be(0);

        maze.World.Entities.SetTransform(prey, new Transform2D(Maze.Centre(30, 5 + tiles)));
        maze.Step(1);

        maze.Ai.PathSearchesLastTick.Should().Be(searches ? 1 : 0);
    }

    [Fact]
    public void Repath_OneTickInTheOpen_KeepsTheWaitAfterAFailedSearch()
    {
        Maze maze = new();
        Entity prey = maze.SpawnPrey(30, 5);
        maze.Seal(30, 5);
        _ = maze.SpawnChaser(20, 5, prey, moves: false);
        List<int> searchTicks = [];
        for (int tick = 1; tick <= 21; tick++)
        {
            // In plain sight on the second tick only.
            maze.World.Entities.SetTransform(prey, new Transform2D(tick == 2 ? Maze.Centre(24, 5) : Maze.Centre(30, 5)));
            maze.Step(1);
            if (maze.Ai.PathSearchesLastTick > 0)
            {
                searchTicks.Add(tick);
            }
        }

        searchTicks.Should().Equal(1, 21);
    }

    private sealed class Maze : ITileWalkabilityGrid
    {
        private readonly TileObstacleGrid _walls = new(64, 40, Tile);
        private ulong _tick;

        public Maze()
        {
            this.World = new WorldSimulation(tickRate: 30) { WorldPhysics = _walls };
            this.Ai = new AiBehaviorSystem(new TestAiBody(), this, Tile);
            this.World.RegisterSystem(this.Ai);
        }

        public WorldSimulation World { get; }

        public AiBehaviorSystem Ai { get; }

        public static Vector2 Centre(int tx, int ty) => new((tx + 0.5f) * Tile, (ty + 0.5f) * Tile);

        public void Wall(int x, int fromY, int toY)
        {
            for (int y = fromY; y <= toY; y++)
            {
                _walls.SetSolid(x, y, true);
            }
        }

        // Solid on all eight sides: the tile itself is open, and no path reaches it.
        public void Seal(int tx, int ty)
        {
            for (int y = ty - 1; y <= ty + 1; y++)
            {
                for (int x = tx - 1; x <= tx + 1; x++)
                {
                    _walls.SetSolid(x, y, x != tx || y != ty);
                }
            }
        }

        public Entity SpawnPrey(int tx, int ty)
        {
            Entity prey = this.World.SpawnEntity(Centre(tx, ty), radius: 5f);
            this.World.Entities.SetHealth(prey, new HealthComponent(100f, 100f));
            return prey;
        }

        public Entity SpawnChaser(int tx, int ty, Entity prey, bool moves = true)
        {
            Entity mob = this.World.SpawnEntity(Centre(tx, ty), radius: 8f);
            if (moves)
            {
                this.World.Entities.SetVelocity(mob, new Velocity2D(Vector2.Zero));
            }

            this.World.Entities.SetComponent(mob, new AiBrainComponent(
                AiState.Chase, Centre(tx, ty), AggroRadius: 0f, AttackRange: 18f, LeashRadius: 4000f, MoveSpeed: 100f, TargetEntity: prey));
            return mob;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                _tick++;
                this.World.Tick(new FixedTickArgs(_tick, 1f / 30f, _tick / 30f));
            }
        }

        public bool IsWalkable(int worldTileX, int worldTileY) => !_walls.IsSolid(worldTileX, worldTileY);

        public float GetMoveCost(int worldTileX, int worldTileY) => 1f;

        public byte GetHeightLevel(int worldTileX, int worldTileY) => 0;

        public bool CanTraverse(int fromX, int fromY, int toX, int toY) => this.IsWalkable(toX, toY);
    }
}
