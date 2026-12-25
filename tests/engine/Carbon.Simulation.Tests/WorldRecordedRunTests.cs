// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Events;
using Carbon.Simulation.Networking;
using Carbon.Simulation.Spatial;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>
/// A run of 600 ticks with a fixed seed whose whole state is recorded: transforms, velocities, jumps and collider masks,
/// the orders of the active list and of the pools, dirty flags, events, and the results of region and overlap queries in
/// the order they are written. A change of how the world is built leaves every digest as it is.
/// </summary>
public sealed class WorldRecordedRunTests
{
    private const int Seed = 272;
    private const int Ticks = 600;
    private const int Bodies = 420;
    private const int BurstBodies = 4200;
    private const int BurstTick = 200;
    private const float CellSize = 32f;

    [Fact]
    public void Tick_OverARecordedRun_KeepsEveryBitOfTheWorld()
    {
        Run run = new();
        run.Play();

        run.Jumps.Should().BeGreaterThan(50, "the run jumps");
        run.Despawns.Should().BeGreaterThan(BurstBodies, "the run despawns and reuses slots");
        run.ClippedOverlaps.Should().BeGreaterThan(0, "an overlap query overflows its stack scratch");
        run.ScanRegions.Should().BeGreaterThan(0, "a region query takes the path over all entities");
        run.BitmapRegions.Should().BeGreaterThan(0, "a region query takes the path over the occupied cells");
        run.Digests().Should().Equal(
            "state=679612ccc61c3894",
            "orders=ec7e876c32a341fe",
            "dirty=ef7c3cf803a60816",
            "events=4e3cb0d35f473482",
            "regions=de1474e0f37f4ce4",
            "overlaps=37e9a44728c6b988",
            "interpolation=d2478eacbcfcfe1b");
    }

    private sealed class Run
    {
        private readonly Random _random = new(Seed);
        private readonly WorldSimulation _world = new(tickRate: 30, cellSize: CellSize) { WorldPhysics = new RecordedGround() };
        private readonly List<Entity> _bodies = new();
        private readonly List<Entity> _burst = new();
        private readonly Entity[] _fewOverlaps = new Entity[4];
        private readonly Entity[] _manyOverlaps = new Entity[1024];
        private readonly int[] _fewIds = new int[6];
        private readonly int[] _manyIds = new int[8192];
        private readonly int[] _candidates = new int[8192];
        private ulong _state = Fnv.Start;
        private ulong _orders = Fnv.Start;
        private ulong _dirty = Fnv.Start;
        private ulong _events = Fnv.Start;
        private ulong _regions = Fnv.Start;
        private ulong _overlaps = Fnv.Start;
        private ulong _interpolation = Fnv.Start;
        private ulong _nextNetworkId = 1;

        public int Jumps { get; private set; }

        public int Despawns { get; private set; }

        public int ClippedOverlaps { get; private set; }

        public int ScanRegions { get; private set; }

        public int BitmapRegions { get; private set; }

        public string[] Digests() =>
        [
            $"state={_state:x16}",
            $"orders={_orders:x16}",
            $"dirty={_dirty:x16}",
            $"events={_events:x16}",
            $"regions={_regions:x16}",
            $"overlaps={_overlaps:x16}",
            $"interpolation={_interpolation:x16}",
        ];

        public void Play()
        {
            for (int i = 0; i < Bodies; i++)
            {
                _bodies.Add(this.Spawn(i));
            }

            for (int tick = 1; tick <= Ticks; tick++)
            {
                this.Act(tick);
                _world.Tick(new FixedTickArgs((ulong)tick, 1f / 30f, tick / 30.0));
                this.Record(tick);
                _world.Events.ClearAll();
                if (tick % 3 == 0)
                {
                    _world.ClearAllDirtyFlags();
                }
            }
        }

        private Vector2 Point() => new(1600f + (_random.NextSingle() * 900f), 300f + (_random.NextSingle() * 850f));

        private Entity Spawn(int kind)
        {
            Vector2 position = this.Point();
            float radius = kind % 37 == 0 ? 40f + (_random.NextSingle() * 50f) : 4f + (_random.NextSingle() * 8f);
            Entity entity = kind % 2 == 0
                ? _world.SpawnNetworkEntity(_nextNetworkId++, position, radius)
                : _world.SpawnEntity(position, radius);

            Collider2D collider = _world.Entities.GetCollider(entity);
            if (kind % 13 == 5)
            {
                float half = kind % 3 == 0 ? 40f : 9f;
                collider = new Collider2D(ColliderKind.Aabb, Box: new Aabb2D(new Vector2(-half, -half * 0.5f), new Vector2(half, half * 0.5f)));
            }

            if (kind % 11 == 3)
            {
                collider = collider with { IsTrigger = true };
            }

            if (kind % 9 == 4)
            {
                collider = CreativeColliders.AsNoClip(collider);
            }

            if (kind % 7 == 2)
            {
                collider = SwimmingColliders.AsSwimmer(collider);
            }

            if (kind % 10 == 6)
            {
                collider = collider with { Layer = 2U, Mask = collider.Mask & ~1U };
            }

            _world.Entities.SetCollider(entity, in collider);
            if (kind % 8 != 7)
            {
                _world.Entities.SetVelocity(entity, new Velocity2D(0f, 0f, kind % 3 == 0 ? 0f : 5f));
            }

            if (kind % 19 == 8)
            {
                _world.Entities.SetComponent(entity, default(Dormant));
            }

            if (kind % 5 == 1)
            {
                _world.Entities.SetHealth(entity, new HealthComponent(100f, 100f));
            }

            return entity;
        }

        private void Act(int tick)
        {
            for (int i = 0; i < 70; i++)
            {
                Entity mover = _bodies[_random.Next(_bodies.Count)];
                Vector2 direction = _random.Next(8) == 0
                    ? Vector2.Zero
                    : new Vector2((_random.NextSingle() * 2f) - 1f, (_random.NextSingle() * 2f) - 1f);
                if (_random.Next(3) == 0)
                {
                    direction = new Vector2(1f, (_random.NextSingle() * 0.5f) - 0.25f); // toward the water
                }

                _world.EnqueueCommand(SimulationCommand.MoveInput(
                    mover,
                    direction,
                    60f + (_random.NextSingle() * 240f),
                    jump: _random.Next(12) == 0,
                    hullSpeed: _random.Next(6) == 0 ? 1.6f : 0f));
            }

            if (tick % 5 == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    _world.EnqueueCommand(SimulationCommand.Teleport(_bodies[_random.Next(_bodies.Count)], this.Point()));
                }
            }

            if (tick % 7 == 0)
            {
                for (int i = 0; i < 5; i++)
                {
                    int at = _random.Next(_bodies.Count);
                    _world.DespawnEntity(_bodies[at]);
                    _bodies.RemoveAt(at);
                }

                for (int i = 0; i < 5; i++)
                {
                    _bodies.Add(this.Spawn(_random.Next(1000)));
                }
            }

            if (tick % 40 == 0)
            {
                _world.SetLinearVelocity(_bodies[_random.Next(_bodies.Count)], new Vector2(120f, -40f));
            }

            if (tick == BurstTick)
            {
                for (int i = 0; i < BurstBodies; i++)
                {
                    Entity entity = _world.SpawnEntity(new Vector2(100f + (i % 70 * 12f), 1300f + (i / 70 * 12f)), radius: 5f);
                    ref Collider2D collider = ref _world.Entities.GetCollider(entity);
                    collider = collider with { IsTrigger = true };
                    if (i % 2 == 0)
                    {
                        _world.Entities.SetComponent(entity, default(Dormant));
                    }

                    _burst.Add(entity);
                }
            }

            if (tick == BurstTick + 8)
            {
                foreach (Entity entity in _burst)
                {
                    _world.DespawnEntity(entity);
                }
            }
        }

        private void Record(int tick)
        {
            EntityRegistry entities = _world.Entities;
            ReadOnlySpan<Entity> active = entities.ActiveEntitiesSpan;
            for (int i = 0; i < active.Length; i++)
            {
                Entity entity = active[i];
                _orders = Fnv.Add(Fnv.Add(_orders, entity.Id), entity.Generation);

                Transform2D transform = entities.GetTransform(entity);
                _state = Fnv.Add(Fnv.Add(_state, transform.Position), transform.Rotation);
                if (entities.HasPreviousTransform(entity))
                {
                    _state = Fnv.Add(_state, entities.GetPreviousTransform(entity).Position);
                }

                if (entities.HasVelocity(entity))
                {
                    Velocity2D velocity = entities.GetVelocity(entity);
                    _state = Fnv.Add(Fnv.Add(_state, velocity.Linear), velocity.Afloat ? 1 : 0);
                }

                if (entities.HasCollider(entity))
                {
                    _state = Fnv.Add(_state, unchecked((int)entities.GetCollider(entity).Mask));
                }

                if (entities.TryGetComponent(entity, out JumpComponent jump))
                {
                    _state = Fnv.Add(Fnv.Add(_state, jump.ElapsedSeconds), jump.DurationSeconds);
                    _state = Fnv.Add(Fnv.Add(_state, jump.CooldownRemaining), jump.PreviousElapsedSeconds);
                    _state = Fnv.Add(Fnv.Add(_state, MathF.Round(jump.VisualHeight, 1)), MathF.Round(jump.PreviousVisualHeight, 1));
                    this.Jumps += jump.IsAirborne && jump.PreviousElapsedSeconds == 0f ? 1 : 0;
                }

                _dirty = Fnv.Add(_dirty, (int)_world.GetDirtyFlags(entity));
            }

            this.RecordPool<Transform2D>();
            this.RecordPool<PreviousTransform2D>();
            this.RecordPool<Velocity2D>();
            this.RecordPool<Collider2D>();
            this.RecordPool<JumpComponent>();
            this.RecordPool<Dormant>();
            this.RecordPool<NetworkIdentity>();
            this.RecordPool<EntityDirtyMask>();
            this.RecordPool<HealthComponent>();

            ReadOnlySpan<EntityDespawnedEvent> despawned = _world.Events.Read<EntityDespawnedEvent>();
            this.Despawns += despawned.Length;
            foreach (EntityDespawnedEvent e in despawned)
            {
                _events = Fnv.Add(Fnv.Add(Fnv.Add(_events, e.Entity.Id), e.Entity.Generation), unchecked((int)e.NetworkId));
            }

            if (tick % 4 == 0 || (tick >= BurstTick && tick < BurstTick + 8))
            {
                this.RecordQueries();
            }

            for (int i = 0; i < 12; i++)
            {
                Entity entity = _bodies[i * 31 % _bodies.Count];
                Transform2D between = _world.History.GetInterpolatedTransform(entity, 0.25f);
                _interpolation = Fnv.Add(Fnv.Add(_interpolation, between.Position), between.Rotation);
                _interpolation = Fnv.Add(_interpolation, _world.History.GetInterpolatedPosition(entity, 0.75f));
                _interpolation = Fnv.Add(_interpolation, MathF.Round(_world.History.GetInterpolatedJumpHeight(entity, 0.5f), 1));
            }
        }

        private void RecordPool<T>() where T : unmanaged
        {
            ReadOnlySpan<int> slots = _world.Entities.GetPool<T>().EntitySlots;
            _orders = Fnv.Add(_orders, slots.Length);
            foreach (int slot in slots)
            {
                _orders = Fnv.Add(_orders, slot);
            }
        }

        private void RecordQueries()
        {
            SpatialHashGrid2D grid = _world.SpatialGrid;
            for (int i = 0; i < 6; i++)
            {
                CellCoord min = grid.WorldToCell(this.Point());
                int span = i < 3 ? 1 + _random.Next(8) : 25 + _random.Next(30);
                CellCoord max = new(min.X + span, min.Y + span);
                if (i >= 3)
                {
                    min = new CellCoord(min.X - 10, min.Y - 10);
                }

                long cells = (long)(max.X - min.X + 1) * (max.Y - min.Y + 1);
                if (max.X - min.X + 1 > 8 && max.Y - min.Y + 1 > 8 && grid.EntityCount < cells)
                {
                    this.ScanRegions++;
                }
                else
                {
                    this.BitmapRegions++;
                }

                grid.QueryRegion(in min, in max, _manyIds, out int count);
                this.RecordIds(_manyIds.AsSpan(0, count));
                grid.QueryRegion(in min, in max, _fewIds, out count);
                this.RecordIds(_fewIds.AsSpan(0, count));
            }

            for (int i = 0; i < 8; i++)
            {
                Vector2 center = i == 0 ? new Vector2(500f, 1600f) : this.Point();
                float radius = i == 0 ? 500f : 10f + (_random.NextSingle() * 200f);
                uint layers = i % 4 == 1 ? 2U : uint.MaxValue;
                bool triggers = i % 3 == 0;

                grid.QueryRadius(center, radius + CellSize, _candidates, out int candidates);
                this.ClippedOverlaps += candidates >= 512 ? 1 : 0;

                _world.Overlaps.Circle(center, radius, _manyOverlaps, out int count, layers, triggers);
                this.RecordOverlaps(_manyOverlaps.AsSpan(0, count));
                _world.Overlaps.Circle(center, radius, _fewOverlaps, out count, layers, triggers);
                this.RecordOverlaps(_fewOverlaps.AsSpan(0, count));
            }
        }

        private void RecordIds(ReadOnlySpan<int> ids)
        {
            _regions = Fnv.Add(_regions, ids.Length);
            foreach (int id in ids)
            {
                _regions = Fnv.Add(_regions, id);
            }
        }

        private void RecordOverlaps(ReadOnlySpan<Entity> found)
        {
            _overlaps = Fnv.Add(_overlaps, found.Length);
            foreach (Entity entity in found)
            {
                _overlaps = Fnv.Add(_overlaps, entity.Id);
            }
        }
    }

    // Walls of tiles, water in the east that only swimmers enter deep, and a cliff in the south that only a jumper crosses.
    private sealed class RecordedGround : IWorldPhysics2D
    {
        private const float Water = 2250f;
        private const float Deep = 2380f;
        private const float Cliff = 1100f;

        private readonly TileObstacleGrid _walls = new(96, 96, 32f);

        public RecordedGround()
        {
            Random random = new(Seed);
            for (int i = 0; i < 90; i++)
            {
                _walls.SetSolid(50 + random.Next(30), 10 + random.Next(26), true);
            }

            for (int y = 14; y < 30; y++)
            {
                _walls.SetSolid(64, y, true);
            }
        }

        public float GetMoveSpeedMultiplier(Vector2 worldPosition) => worldPosition.X >= Water ? 0.5f : 1f;

        public bool FloatsHull(Vector2 worldPosition) => worldPosition.X >= Water;

        public bool ResolveCircleCollision(ref Vector2 position, float radius, out Vector2 pushNormal) =>
            _walls.ResolveCircle(ref position, radius, out pushNormal);

        public bool ResolveCircleCollision(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal)
        {
            bool hit = _walls.ResolveCircle(ref position, radius, out pushNormal);
            if (!TerrainMask.CanSwim(terrainMask) && position.X > Deep)
            {
                position.X = Deep;
                pushNormal = -Vector2.UnitX;
                hit = true;
            }

            if (!TerrainMask.IsJumping(terrainMask) && position.Y > Cliff && position.Y < Cliff + 20f)
            {
                position.Y = Cliff;
                pushNormal = -Vector2.UnitY;
                hit = true;
            }

            return hit;
        }

        public bool ResolveAabbCollision(ref Vector2 position, in Aabb2D localBox, out Vector2 pushNormal) =>
            _walls.ResolveAabb(ref position, in localBox, out pushNormal);

        public bool Raycast(in Ray2D ray, out RaycastHit2D hit) => _walls.Raycast(in ray, out hit);
    }

    private static class Fnv
    {
        public const ulong Start = 14695981039346656037UL;

        public static ulong Add(ulong hash, int value)
        {
            uint bits = unchecked((uint)value);
            for (int i = 0; i < 4; i++)
            {
                hash = unchecked((hash ^ ((bits >> (i * 8)) & 0xFFU)) * 1099511628211UL);
            }

            return hash;
        }

        public static ulong Add(ulong hash, float value) => Add(hash, BitConverter.SingleToInt32Bits(value));

        public static ulong Add(ulong hash, Vector2 value) => Add(Add(hash, value.X), value.Y);
    }
}
