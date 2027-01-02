// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.AI.Threat;
using Carbon.Maps.Navigation;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.AI.Tests;

/// <summary>
/// One long run of the minds, written down and hashed: position, velocity, health and brain of every actor on every tick.
/// A change that is meant to keep the behaviour keeps the hash; one that changes it updates it and says which actors.
/// ADR-144 (D7, D8) replaced it: a water creature looks and steers by the world's two rays, so the fish and the wader
/// move differently and every other actor as before.
/// </summary>
public sealed class AiRecordedRunTests(ITestOutputHelper output)
{
    private const string GoldenHash = "AC3FCB9D1B2E903229D00D8242CB3316BB97A8F14B03489E47D30C068635FBC4";
    private const int Ticks = 5000;

    [Fact]
    public void Update_WallsWaterCliffsPacksAndPrey_GivesTheRecordedHistory()
    {
        using Run run = new();
        run.Step(Ticks);

        output.WriteLine(run.Summary);
        foreach ((string actor, string history) in run.Histories)
        {
            output.WriteLine($"{actor}: {history}");
        }

        run.Transitions.Keys.Should().Contain(
        [
            (AiState.Idle, AiState.Chase), (AiState.Patrol, AiState.Chase),
            (AiState.Chase, AiState.Attack), (AiState.Chase, AiState.Flee), (AiState.Chase, AiState.ReturnHome), (AiState.Chase, AiState.Idle),
            (AiState.Attack, AiState.Chase), (AiState.Attack, AiState.Flee), (AiState.Attack, AiState.ReturnHome), (AiState.Attack, AiState.Idle),
            (AiState.Flee, AiState.Chase), (AiState.Flee, AiState.ReturnHome), (AiState.Flee, AiState.Idle),
            (AiState.ReturnHome, AiState.Idle), (AiState.ReturnHome, AiState.Patrol),
        ], "the run has to reach every change of mind: {0}", run.Summary);
        // Nobody is born during the run, nobody lies in wait and nobody stalks: arriving (ADR-134), lying hidden (ADR-227)
        // and stalking (ADR-231) are pinned by the creature and host tests instead.
        run.StatesSeen.Should().Contain(Enum.GetValues<AiState>().Where(state => state is not (AiState.Arriving or AiState.Hidden or AiState.Stalk)));
        run.FleesStarted.Should().BeGreaterThan(0);
        run.MovedHome.Should().BeGreaterThan(0, "somebody stuck on the way home is moved there");
        run.Jumps.Should().BeGreaterThan(0, "somebody takes a single cliff");
        run.Searches.Should().BeGreaterThan(0);
        run.Deferred.Should().BeGreaterThan(0, "the path budget of a tick runs out");
        run.SatOut.Should().BeGreaterThan(0, "somebody far away thinks less often");
        run.Hash().Should().Be(GoldenHash, "the history of this run is pinned: {0}", run.Summary);
    }

    private enum Prey
    {
        West = 0,
        Wall = 1,
        Lake = 2,
        Cliff = 3,
        Post = 4,
        Sealed = 5,
        Decoy = 6,
        Runner = 7,
    }

    private sealed class Run : IDisposable
    {
        private const float Tile = 32f;
        private const uint PreyLayer = 2;
        private const uint MonsterLayer = 4;

        private readonly Terrain _terrain = new(96, 96, Tile);
        private readonly WorldSimulation _world;
        private readonly AiBehaviorSystem _ai;
        private readonly MemoryStream _record = new();
        private readonly BinaryWriter _writer;
        private readonly List<(string Name, Entity Entity)> _monsters = [];
        private readonly Dictionary<Prey, Route> _prey = [];
        private readonly Dictionary<Entity, AiState> _states = [];
        private readonly Dictionary<Entity, int> _thoughts = [];
        private readonly Dictionary<Entity, List<string>> _histories = [];
        private ulong _tick;

        public Run()
        {
            _writer = new BinaryWriter(_record);
            _world = new WorldSimulation(tickRate: 30) { WorldPhysics = _terrain };
            TestAiBody body = new()
            {
                Held = this.IsHeld,
                WindingUp = entity => (_tick + (ulong)entity.Id) % 50 < 20,
                SpeedScale = entity =>
                {
                    _thoughts[entity] = _thoughts.GetValueOrDefault(entity) + 1;
                    return entity.Id % 7 == 0 ? 0.5f : 1f;
                },
                Fled = entity =>
                {
                    this.FleesStarted++;
                    _writer.Write(entity.Id);
                },
            };
            _ai = new AiBehaviorSystem(body, _terrain, Tile, MonsterLayer)
            {
                MaxPathSearchesPerTick = 2,
                WatchRadius = 640f,
                GetDetectionScale = static position => position.X > 2000f && position.Y < 1100f ? 0.8f : 1f,
            };
            _world.RegisterSystem(_ai);
            this.Build();
        }

        public Dictionary<(AiState From, AiState To), int> Transitions { get; } = [];

        public HashSet<AiState> StatesSeen { get; } = [];

        public int FleesStarted { get; private set; }

        public int MovedHome { get; private set; }

        public int Jumps { get; private set; }

        public int Searches { get; private set; }

        public int Deferred { get; private set; }

        public int SatOut { get; private set; }

        public string Summary =>
            string.Join(", ", this.Transitions.OrderBy(t => t.Key).Select(t => $"{t.Key.From}>{t.Key.To} {t.Value}")) +
            $"; fled {this.FleesStarted}, moved home {this.MovedHome}, jumps {this.Jumps}, searches {this.Searches}, deferred {this.Deferred}, sat out {this.SatOut}";

        public IEnumerable<(string Actor, string History)> Histories =>
            _monsters.Select(m => (m.Name, string.Join(' ', _histories.GetValueOrDefault(m.Entity) ?? [])));

        public void Dispose()
        {
            _writer.Dispose();
            _record.Dispose();
        }

        public string Hash()
        {
            _writer.Flush();
            return Convert.ToHexString(SHA256.HashData(_record.ToArray()));
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                _tick++;
                this.Script();
                this.StepOnce();
            }
        }

        private static Vector2 At(float tileX, float tileY) => new((tileX + 0.5f) * Tile, (tileY + 0.5f) * Tile);

        private void Build()
        {
            // A wall with one gap, a sealed room, a lake with a deep middle, a plateau one level up and a patch of mud.
            for (int y = 4; y <= 26; y++)
            {
                if (y is < 14 or > 16)
                {
                    _terrain.Wall(20, y);
                }
            }

            for (int i = 40; i <= 46; i++)
            {
                _terrain.Wall(i, 40);
                _terrain.Wall(i, 46);
                _terrain.Wall(40, i);
                _terrain.Wall(46, i);
            }

            _terrain.Water(58, 8, 80, 30, tier: 2);
            _terrain.Water(66, 16, 72, 22, tier: 4);
            _terrain.Raise(8, 60, 30, 80);
            _terrain.Mud(28, 8, 34, 20);

            _prey[Prey.West] = this.Walker([At(6, 6), At(14, 6), At(14, 14), At(6, 14)], 90f);
            _prey[Prey.Wall] = this.Walker([At(24, 8), At(24, 24), At(16, 24), At(16, 15), At(30, 15)], 110f);
            _prey[Prey.Lake] = this.Walker([At(56, 12), At(62, 12), At(62, 28), At(56, 28)], 60f);
            _prey[Prey.Cliff] = this.Walker([At(18, 56), At(18, 68), At(34, 70), At(18, 68)], 80f);
            _prey[Prey.Post] = this.Walker([At(56, 60), At(70, 60), At(70, 72), At(56, 72)], 70f);
            _prey[Prey.Sealed] = this.Walker([At(43, 43)], 0f);
            _prey[Prey.Decoy] = this.Walker([At(8, 8), At(12, 12)], 40f);
            _prey[Prey.Runner] = this.Walker([At(10, 36), At(80, 36), At(80, 52), At(10, 52)], 170f);

            // A pack that surrounds, some of it slowed, and two loners beside it.
            for (int i = 0; i < 5; i++)
            {
                _ = this.Monster($"pack{i}", At(9 + (i % 3), 9 + (i / 3)), new AiTacticsComponent(
                    PackId: 1, AssistRadius: 220f, SurroundRadius: 26f, ThreatSwitchMargin: 1.1f, NightAggroMultiplier: 1.3f, NightLeashMultiplier: 1.2f));
            }

            _ = this.Monster("loner", At(4, 18), aggro: 90f, leash: 260f);
            _ = this.Monster("watcher", At(17, 9), patrol: 80f);

            // Behind the wall: detours through the gap, and give-up.
            for (int i = 0; i < 4; i++)
            {
                _ = this.Monster($"behind{i}", At(17, 6 + (i * 5)), new AiTacticsComponent(GiveUpTicks: 150), aggro: 320f, leash: 420f, patrol: i % 2 == 0 ? 64f : 0f);
            }

            // Runaways with a pack that answers, hurt by the script.
            for (int i = 0; i < 4; i++)
            {
                _ = this.Monster($"coward{i}", At(28 + i, 17), new AiTacticsComponent(
                    PackId: 2, AssistRadius: 260f, FleeHealthFraction: 0.5f, FleeTicks: 45), aggro: 200f, leash: 520f);
            }

            // Runs from the middle of a fight.
            _ = this.Monster("brawler", At(10, 17), new AiTacticsComponent(FleeHealthFraction: 0.5f, FleeTicks: 40), aggro: 300f, leash: 700f);

            // Water creatures, and a waterside walker.
            _ = this.Monster("fish0", At(62, 14), aggro: 220f, leash: 400f, waterBound: true, patrol: 96f);
            _ = this.Monster("fish1", At(64, 26), aggro: 220f, leash: 400f, waterBound: true);
            _ = this.Monster("wader", At(66, 26), aggro: 300f, leash: 700f);

            // On and under the plateau.
            _ = this.Monster("climber0", At(14, 70), aggro: 420f, leash: 900f);
            _ = this.Monster("climber1", At(24, 64), aggro: 420f, leash: 900f, patrol: 96f);
            _ = this.Monster("climber2", At(34, 62), aggro: 260f, leash: 700f);

            // A defence: marchers on the way to a post, one of which runs away when hurt.
            for (int i = 0; i < 4; i++)
            {
                _ = this.Monster($"marcher{i}", At(50 + i, 80), new AiTacticsComponent(
                    FleeHealthFraction: i == 3 ? 0.5f : 0f, FleeTicks: 40), aggro: 260f, leash: 900f, post: At(63, 66));
            }

            // Hopeless: the prey sits in the sealed room, and one monster lives in there with it too far to see out.
            for (int i = 0; i < 6; i++)
            {
                _ = this.Monster($"besieger{i}", At(34, 38 + (i * 2)), aggro: 0f, leash: 1200f);
            }

            // Its home is in the sealed room: it cannot walk back and is moved there.
            Entity shutOut = this.Monster("shutout", At(52, 43), aggro: 0f, leash: 2000f);
            this.Change(shutOut, brain => brain with { State = AiState.ReturnHome, HomePosition = At(43, 45) });

            // Far from everyone: thinks every fourth tick.
            for (int i = 0; i < 3; i++)
            {
                _ = this.Monster($"far{i}", At(86 + (i * 2), 88), patrol: 128f, unwatched: true, aggro: 120f);
            }

            Entity farHurt = this.Monster("farReturner", At(90, 80), aggro: 0f, patrol: 64f, unwatched: true);
            this.Change(farHurt, brain => brain with { State = AiState.ReturnHome, HomePosition = At(84, 80) });
        }

        private Route Walker(Vector2[] corners, float speed)
        {
            Entity entity = _world.SpawnEntity(corners[0], 8f);
            _world.Entities.SetCollider(entity, new Collider2D(ColliderKind.Circle, Radius: 8f, Layer: PreyLayer));
            _world.Entities.SetHealth(entity, new HealthComponent(100f, 100f));
            return new Route(entity, corners, speed);
        }

        private Entity Monster(
            string name,
            Vector2 position,
            AiTacticsComponent tactics = default,
            float aggro = 180f,
            float leash = 480f,
            float patrol = 0f,
            bool waterBound = false,
            Vector2? post = null,
            bool unwatched = false)
        {
            Entity entity = _world.SpawnEntity(position, 8f);
            uint mask = waterBound ? TerrainMask.WaterBound(uint.MaxValue, 1, 5) : uint.MaxValue;
            _world.Entities.SetCollider(entity, new Collider2D(ColliderKind.Circle, Radius: 8f, Layer: MonsterLayer, Mask: mask));
            _world.Entities.SetVelocity(entity, new Velocity2D(Vector2.Zero));
            _world.Entities.SetHealth(entity, new HealthComponent(100f, 100f));
            _world.Entities.SetComponent(entity, new AiBrainComponent(
                patrol > 0f ? AiState.Patrol : AiState.Idle,
                post ?? position,
                aggro,
                AttackRange: 30f,
                leash,
                MoveSpeed: 95f,
                TargetLayerMask: PreyLayer,
                PatrolRadius: patrol,
                Marches: post is not null,
                SlowsWhenUnwatched: unwatched));
            if (tactics != default)
            {
                _world.Entities.SetComponent(entity, tactics);
            }

            _monsters.Add((name, entity));
            _states[entity] = _world.Entities.GetComponent<AiBrainComponent>(entity).State;
            return entity;
        }

        private void Change(Entity entity, Func<AiBrainComponent, AiBrainComponent> change)
        {
            _world.Entities.SetComponent(entity, change(_world.Entities.GetComponent<AiBrainComponent>(entity)));
            _states[entity] = _world.Entities.GetComponent<AiBrainComponent>(entity).State;
        }

        private Entity Named(string name) => _monsters.Find(m => m.Name == name).Entity;

        private bool IsHeld(Entity entity) =>
            (_tick % 400 is >= 100 and < 160 && entity.Id == this.Named("pack1").Id) ||
            (_tick % 500 is >= 200 and < 420 && entity.Id == this.Named("wader").Id);

        private void Script()
        {
            foreach ((Prey which, Route route) in _prey)
            {
                // Each prey is down for a while now and then, at its own times, and comes back where it started.
                ulong phase = (_tick + ((ulong)which * 171UL)) % 900UL;
                if (phase >= 780UL || _tick < route.DownUntil)
                {
                    _world.Entities.SetHealth(route.Entity, new HealthComponent(0f, 100f));
                    continue;
                }

                if (phase == 0UL || (_tick == route.DownUntil && phase < 780UL))
                {
                    _world.Entities.SetHealth(route.Entity, new HealthComponent(100f, 100f));
                    route.Restart();
                }

                _world.Entities.SetTransform(route.Entity, new Transform2D(route.Advance(1f / 30f)));
            }

            this.Provoke("brawler");
            this.Provoke("marcher3");
            if (_tick % 600 < 120 && this.Brain("marcher0") is { State: AiState.Attack } marching)
            {
                this.Fell(marching.TargetEntity);
            }

            // Blows: the monster loses health and holds it against whoever struck, as the server does.
            if (_tick % 90 == 0)
            {
                int turn = (int)(_tick / 90);
                this.Strike($"coward{turn % 4}", Prey.Wall, 30f);
                this.Strike($"pack{turn % 5}", turn % 2 == 0 ? Prey.West : Prey.Decoy, 8f);
                this.Strike("marcher3", Prey.Post, 30f);
                this.Strike($"besieger{turn % 6}", Prey.Sealed, 1f);
            }

            if (_tick % 1000 == 500)
            {
                foreach ((_, Entity monster) in _monsters)
                {
                    _world.Entities.SetHealth(monster, new HealthComponent(100f, 100f));
                }
            }

            if (_tick % 700 == 300)
            {
                this.Threat(this.Named("pack0")).Taunt(_prey[Prey.Decoy].Entity, _tick + 90);
                this.Threat(this.Named("pack2")).Taunt(_prey[Prey.Decoy].Entity, _tick + 90);
            }

            _ai.IsNight = _tick % 2400 >= 1500;
            _ai.NightAggroBonusMultiplier = _tick % 4800 >= 3600 ? 1.4f : 1f;
        }

        private void Strike(string name, Prey attacker, float damage)
        {
            Entity monster = this.Named(name);
            HealthComponent health = _world.Entities.GetHealth(monster);
            _world.Entities.SetHealth(monster, new HealthComponent(MathF.Max(1f, health.Current - damage), health.Max));
            this.Threat(monster).AddThreat(_prey[attacker].Entity, damage * 2f);
        }

        // Hurts it while it strikes, so it runs from a fight, and every other time fells whom it runs from.
        private void Provoke(string name)
        {
            AiBrainComponent brain = this.Brain(name);
            Entity monster = this.Named(name);
            if (brain.State == AiState.Attack && !brain.HasFled)
            {
                _world.Entities.SetHealth(monster, new HealthComponent(30f, 100f));
            }
            else if (brain.State == AiState.Flee && brain.FleeRemainingTicks == 20 && _tick / 300 % 2 == 0)
            {
                this.Fell(brain.TargetEntity);
            }
            else if (brain.State == AiState.Idle && brain.HasFled)
            {
                _world.Entities.SetHealth(monster, new HealthComponent(100f, 100f));
                this.Change(monster, fled => fled with { HasFled = false });
            }
        }

        private void Fell(Entity target)
        {
            foreach ((_, Route route) in _prey)
            {
                if (route.Entity == target && _tick >= route.DownUntil)
                {
                    route.DownUntil = _tick + 60UL;
                }
            }
        }

        private AiBrainComponent Brain(string name) => _world.Entities.GetComponent<AiBrainComponent>(this.Named(name));

        private ThreatTable Threat(Entity monster) =>
            _world.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(monster, static () => new ThreatTable());

        private void StepOnce()
        {
            _ai.ClearWatchers();
            foreach ((_, Route route) in _prey)
            {
                _ai.AddWatcher(_world.Entities.GetTransform(route.Entity).Position);
            }

            _thoughts.Clear();
            _ = _world.Update(1.0 / 30.0);
            this.Searches += _ai.PathSearchesLastTick;
            this.Deferred += _ai.PathSearchesDeferredLastTick;

            foreach ((string name, Entity monster) in _monsters)
            {
                Vector2 position = _world.Entities.GetTransform(monster).Position;
                Vector2 velocity = _world.Entities.GetVelocity(monster).Linear;
                AiBrainComponent brain = _world.Entities.GetComponent<AiBrainComponent>(monster);
                this.Write(position, velocity, _world.Entities.GetHealth(monster).Current, in brain);

                this.StatesSeen.Add(brain.State);
                if (!_thoughts.ContainsKey(monster) && !this.IsHeld(monster))
                {
                    this.SatOut++;
                }

                if (_world.Entities.TryGetComponent(monster, out JumpComponent jump) && jump.IsAirborne && jump.ElapsedSeconds <= 1f / 30f)
                {
                    this.Jumps++;
                }

                AiState before = _states[monster];
                if (before == brain.State)
                {
                    continue;
                }

                _states[monster] = brain.State;
                this.Transitions[(before, brain.State)] = this.Transitions.GetValueOrDefault((before, brain.State)) + 1;
                if (!_histories.TryGetValue(monster, out List<string>? history))
                {
                    _histories[monster] = history = [];
                }

                history.Add($"{_tick}:{brain.State}");
                if (before == AiState.ReturnHome && position == brain.HomePosition)
                {
                    this.MovedHome++;
                }
            }
        }

        private void Write(Vector2 position, Vector2 velocity, float health, in AiBrainComponent brain)
        {
            _writer.Write(position.X);
            _writer.Write(position.Y);
            _writer.Write(velocity.X);
            _writer.Write(velocity.Y);
            _writer.Write(health);
            _writer.Write((byte)brain.State);
            _writer.Write(brain.HomePosition.X);
            _writer.Write(brain.HomePosition.Y);
            _writer.Write(brain.TargetEntity.IsValid ? brain.TargetEntity.Id : -1);
            _writer.Write(brain.PatrolDestination.X);
            _writer.Write(brain.PatrolDestination.Y);
            _writer.Write(brain.PatrolWaitTicks);
            _writer.Write(brain.RepathCooldownTicks);
            _writer.Write(brain.ChaseTicks);
            _writer.Write(brain.FleeRemainingTicks);
            _writer.Write(brain.HasFled);
            _writer.Write(brain.LastProgressPosition.X);
            _writer.Write(brain.LastProgressPosition.Y);
            _writer.Write(brain.StuckTicks);
            _writer.Write(brain.UnstuckStrafeSign);
        }
    }

    private sealed class Route(Entity entity, Vector2[] corners, float speed)
    {
        private int _next = 1;
        private Vector2 _position = corners[0];

        public Entity Entity { get; } = entity;

        public ulong DownUntil { get; set; }

        public void Restart()
        {
            _next = 1;
            _position = corners[0];
        }

        public Vector2 Advance(float seconds)
        {
            Vector2 goal = corners[_next % corners.Length];
            Vector2 delta = goal - _position;
            float step = speed * seconds;
            if (delta.Length() <= step)
            {
                _position = goal;
                _next++;
            }
            else
            {
                _position += Vector2.Normalize(delta) * step;
            }

            return _position;
        }
    }

    private sealed class Terrain(int width, int height, float tileSize) : IWorldPhysics2D, ITileWalkabilityGrid
    {
        private readonly TileObstacleGrid _walls = new(width, height, tileSize);
        private readonly byte[] _water = new byte[width * height];
        private readonly byte[] _level = new byte[width * height];
        private readonly bool[] _mud = new bool[width * height];

        public void Wall(int x, int y) => _walls.SetSolid(x, y, true);

        public void Water(int fromX, int fromY, int toX, int toY, byte tier) => Fill(_water, fromX, fromY, toX, toY, tier);

        public void Raise(int fromX, int fromY, int toX, int toY) => Fill(_level, fromX, fromY, toX, toY, (byte)1);

        public void Mud(int fromX, int fromY, int toX, int toY) => Fill(_mud, fromX, fromY, toX, toY, true);

        public float GetMoveSpeedMultiplier(Vector2 worldPosition)
        {
            int x = (int)MathF.Floor(worldPosition.X / tileSize);
            int y = (int)MathF.Floor(worldPosition.Y / tileSize);
            return this.Contains(x, y) && _mud[(y * width) + x] ? 0.6f : 1f;
        }

        public bool ResolveCircleCollision(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal) =>
            _walls.ResolveCircleCollision(ref position, radius, terrainMask, out pushNormal);

        public bool RaycastSight(in Ray2D ray, out RaycastHit2D hit) => _walls.RaycastSight(in ray, out hit);

        public bool RaycastWay(in Ray2D ray, uint terrainMask, out RaycastHit2D hit)
        {
            // Walls stop everybody; a water creature's way ends where its own water does, tried each half tile.
            if (TerrainMask.IsWaterBound(terrainMask))
            {
                int steps = Math.Max(1, (int)MathF.Ceiling(ray.MaxDistance / (tileSize * 0.5f)));
                for (int step = 1; step <= steps; step++)
                {
                    float distance = ray.MaxDistance * step / steps;
                    Vector2 at = ray.GetPoint(distance);
                    if (!this.IsOpen((int)MathF.Floor(at.X / tileSize), (int)MathF.Floor(at.Y / tileSize), terrainMask))
                    {
                        hit = new RaycastHit2D(true, distance, at, -ray.Direction);
                        return true;
                    }
                }
            }

            return this.RaycastSight(in ray, out hit);
        }

        public float GetMoveCost(int worldTileX, int worldTileY) => this.IsWalkable(worldTileX, worldTileY) ? 1f : float.PositiveInfinity;

        public bool IsWalkable(int worldTileX, int worldTileY) => this.IsOpen(worldTileX, worldTileY, uint.MaxValue);

        public byte GetHeightLevel(int worldTileX, int worldTileY) =>
            this.Contains(worldTileX, worldTileY) ? _level[(worldTileY * width) + worldTileX] : (byte)0;

        public bool CanTraverse(int fromX, int fromY, int toX, int toY) => this.CanTraverse(fromX, fromY, toX, toY, uint.MaxValue);

        public ITileWalkabilityGrid ForTerrainMask(uint terrainMask) => new Masked(this, terrainMask);

        private static void Fill<T>(T[] tiles, int fromX, int fromY, int toX, int toY, T value, int width = 96)
        {
            for (int y = fromY; y <= toY; y++)
            {
                for (int x = fromX; x <= toX; x++)
                {
                    tiles[(y * width) + x] = value;
                }
            }
        }

        private bool Contains(int x, int y) => x >= 0 && x < width && y >= 0 && y < height;

        private bool IsOpen(int x, int y, uint mask) =>
            !_walls.IsSolid(x, y) && TerrainMask.AllowsWaterTier(mask, _water[(y * width) + x]);

        private bool CanTraverse(int fromX, int fromY, int toX, int toY, uint mask)
        {
            if (!this.IsOpen(toX, toY, mask) ||
                (toX != fromX && toY != fromY && !this.IsOpen(toX, fromY, mask) && !this.IsOpen(fromX, toY, mask)))
            {
                return false;
            }

            int rise = Math.Abs(this.GetHeightLevel(fromX, fromY) - this.GetHeightLevel(toX, toY));
            return rise == 0 || (rise == 1 && TerrainMask.IsJumping(mask));
        }

        private sealed class Masked(Terrain terrain, uint mask) : ITileWalkabilityGrid
        {
            public float GetMoveCost(int worldTileX, int worldTileY) => this.IsWalkable(worldTileX, worldTileY) ? 1f : float.PositiveInfinity;

            public bool IsWalkable(int worldTileX, int worldTileY) => terrain.IsOpen(worldTileX, worldTileY, mask);

            public byte GetHeightLevel(int worldTileX, int worldTileY) => terrain.GetHeightLevel(worldTileX, worldTileY);

            public bool CanTraverse(int fromX, int fromY, int toX, int toY) => terrain.CanTraverse(fromX, fromY, toX, toY, mask);
        }
    }
}
