// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Entities.Presence;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World;
using Carbon.Application.World.Monsters.Stalking;
using Carbon.Application.World.Players;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Creatures.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The one that follows (ADR-231): who gets it, that it is one, and that its leap can be foiled.</summary>
public sealed class StalkingWorldTests
{
    private const float Tile = 32f;

    // Alone and far out for the configured three minutes, and a little over.
    private const int WaitTicks = 30 * 190;

    [Fact]
    public void StepLocked_ALonePlayerFarFromTheWayUp_IsFollowedByOneBornOutOfSight()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);

        rig.Run(30 * 150);
        rig.StalkerOf(hero).Should().Be(Entity.Null, "nothing comes before the three minutes are up");
        rig.Run(WaitTicks - (30 * 150), until: () => rig.StalkerOf(hero) != Entity.Null);

        Entity stalker = rig.StalkerOf(hero);
        stalker.Should().NotBe(Entity.Null);
        rig.World.Simulation.Entities.GetComponent<AiBrainComponent>(stalker).State.Should().Be(AiState.Stalk);
        Vector2.Distance(rig.Position(stalker), rig.Position(hero.State.Entity)).Should().BeGreaterThan(16f * Tile);
        rig.Monsters().Should().ContainSingle();
    }

    [Fact]
    public void StepLocked_NearTheWayUp_NothingComes()
    {
        Rig rig = new();
        Hero hero = rig.Enter(1UL, rig.World.DefaultSpawnWorldPosition);
        rig.Step.Ground.IsNearAscent(rig.Position(hero.State.Entity), 60).Should().BeTrue("one arrives at a shaft");

        rig.Run(WaitTicks);

        rig.StalkerOf(hero).Should().Be(Entity.Null);
    }

    [Fact]
    public void StepLocked_WithCompany_NothingComes()
    {
        Rig rig = new();
        Vector2 far = rig.FarGround();
        Hero first = rig.Enter(1UL, far);
        Hero second = rig.Enter(2UL, far + new Vector2(5f * Tile, 0f));

        rig.Run(WaitTicks);

        rig.StalkerOf(first).Should().Be(Entity.Null);
        rig.StalkerOf(second).Should().Be(Entity.Null);
    }

    [Fact]
    public void StepLocked_WhenThePlayerLeaves_NothingOfItIsLeft()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        rig.Run(WaitTicks, until: () => rig.StalkerOf(hero) != Entity.Null);
        Entity stalker = rig.StalkerOf(hero);
        stalker.Should().NotBe(Entity.Null);

        rig.World.LeaveWorld(1UL);
        rig.Run(5);

        rig.World.Simulation.Entities.IsAlive(stalker).Should().BeFalse();
        rig.Monsters().Should().BeEmpty();
    }

    [Fact]
    public void StepLocked_AfterAReconnect_ThereIsStillOnlyOne()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        rig.Run(WaitTicks, until: () => rig.StalkerOf(hero) != Entity.Null);
        rig.StalkerOf(hero).Should().NotBe(Entity.Null);
        Vector2 at = rig.Position(hero.State.Entity);

        rig.World.LeaveWorld(1UL);
        rig.Run(5);
        Hero back = rig.Enter(2UL, at, hero.State.SourceCharacter.Id);
        rig.Run(WaitTicks);

        rig.StalkerOf(back).Should().Be(Entity.Null, "the pause holds for the character, whatever the connection");
        rig.Monsters().Should().BeEmpty();
    }

    [Fact]
    public void StepLocked_InAFight_NothingComes()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);

        for (int i = 0; i < WaitTicks / 30; i++)
        {
            hero.State.LastCombatDamageTick = WorldProbe.Clock(rig.World).CurrentTick;
            rig.Run(30);
        }

        rig.StalkerOf(hero).Should().Be(Entity.Null);
    }

    [Theory]
    [InlineData("overworld")]
    [InlineData("caverns")]
    public void Worlds_AboveTheLandUnderTheMines_HaveNothingThatFollows(string worldId)
    {
        WorldDirectory directory = TestWorld.CreateDirectory(new RecordingSink(), d => d);

        WorldProbe.Stalking(directory.Worlds.Single(w => w.WorldId == worldId)).Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stalk_ALightThatStands_IsNeverEnteredAndNeverLeaptInto(bool isSinking)
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        Entity stalker = rig.Arrange(hero);
        Vector2 target = rig.Position(hero.State.Entity);
        CircleLight fire = new(target, 10f * Tile);
        WorldProbe.CreatureSystemsOf(rig.World).Ai.StalkLight = fire;
        rig.Put(stalker, target + (Vector2.Normalize(rig.Position(stalker) - target) * (13f * Tile)));
        Hunt hunt = rig.Step.HuntOf(hero.State.SourceCharacter.Id)!;

        for (int i = 0; i < 30 * 3; i++)
        {
            hunt.Phase = isSinking ? HuntPhase.Sinking : HuntPhase.Following;
            hunt.PhaseSeconds = 0f;
            hunt.FollowSeconds = 100f;
            rig.Run(1);
            fire.IsLit(rig.Position(stalker)).Should().BeFalse("tick {0}", i);
        }
    }

    private sealed class CircleLight(Vector2 middle, float radius) : IStalkLight
    {
        public bool IsLit(Vector2 position) => Vector2.DistanceSquared(position, middle) < radius * radius;
    }

    [Fact]
    public void StepLocked_WhileOneFollows_AllocatesNothing()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        rig.Arrange(hero);
        Hunt hunt = rig.Step.HuntOf(hero.State.SourceCharacter.Id)!;
        hunt.Phase = HuntPhase.Following;
        hunt.FollowSeconds = float.MaxValue;

        AllocationResult result = AllocationProbe.Measure(
            300,
            warmupIterations: 100,
            _ =>
            {
                hunt.SeenTick = WorldProbe.Clock(rig.World).CurrentTick;
                rig.Step.StepLocked();
            });

        result.Bytes.Should().Be(0L, result.ToString());
    }

    [Theory]
    [InlineData("company")]
    [InlineData("ascent")]
    [InlineData("death")]
    public void StepLocked_WhenItGivesUp_NothingOfItIsLeft(string reason)
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        rig.Run(WaitTicks, until: () => rig.StalkerOf(hero) != Entity.Null);
        rig.StalkerOf(hero).Should().NotBe(Entity.Null);

        switch (reason)
        {
            case "company":
                _ = rig.Enter(2UL, rig.Position(hero.State.Entity));
                break;
            case "ascent":
                rig.Put(hero.State.Entity, rig.World.DefaultSpawnWorldPosition);
                break;
            default:
                hero.State.IsDead = true;
                break;
        }

        rig.Run(30 * 15, until: () => rig.StalkerOf(hero) == Entity.Null);

        rig.StalkerOf(hero).Should().Be(Entity.Null);
        rig.Monsters().Should().BeEmpty();
    }

    [Fact]
    public void Picture_UntilItIsStruck_SaysItIsHidden()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        Entity stalker = rig.Arrange(hero);
        ulong networkId = rig.World.Simulation.Entities.GetComponent<NetworkIdentity>(stalker).NetworkId;

        rig.Run(2);

        (ulong ConnectionId, EntitySpawnSnapshot Snapshot)[] sent = [.. rig.Sink.Spawns.Where(s => s.Snapshot.NetworkId == networkId)];
        sent.Should().NotBeEmpty("it stands beside its target");
        sent.Should().OnlyContain(s => ((ActorVisualEffectMask)s.Snapshot.VisualEffects).HasFlag(ActorVisualEffectMask.Hidden));
    }

    [Fact]
    public void Stalk_WhileTheCarriedLightDoesNotSink_StaysAtItsEdge()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            Rig rig = new();
            Hero hero = rig.EnterFar(seed);
            Entity stalker = rig.Arrange(hero);
            Hunt hunt = rig.Step.HuntOf(hero.State.SourceCharacter.Id)!;
            hunt.Phase = HuntPhase.Following;
            rig.Put(stalker, rig.Position(hero.State.Entity) + new Vector2(12f * Tile, 0f));

            float nearest = float.MaxValue;
            for (int i = 0; i < 30 * 8; i++)
            {
                hunt.FollowSeconds = 100f;
                rig.Run(1);
                if (rig.StalkerOf(hero) != stalker)
                {
                    break;
                }

                nearest = MathF.Min(nearest, Vector2.Distance(rig.Position(stalker), rig.Position(hero.State.Entity)));
            }

            float keep = rig.World.Simulation.Entities.GetComponent<StalkComponent>(stalker).KeepDistance;
            nearest.Should().BeGreaterThan(keep - Tile, "seed {0}", seed);
        }
    }

    [Fact]
    public void Leap_AStandingLightReachedInTheSign_FoilsIt()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        Entity stalker = rig.Arrange(hero);
        float full = rig.World.Simulation.Entities.GetHealth(hero.State.Entity).Max;
        (int x, int y) = TileOf(rig.Position(hero.State.Entity));

        (int sign, float lowest) = rig.WatchLeap(
            hero, stalker, onSign: () => rig.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.Campfire));

        sign.Should().BeGreaterThan(0).And.BeLessThan(36);
        lowest.Should().Be(full);
    }

    private static (int X, int Y) TileOf(Vector2 at) => ((int)MathF.Floor(at.X / Tile), (int)MathF.Floor(at.Y / Tile));

    [Fact]
    public void Stalk_APlayerStandingBehindAWall_IsComeAfterUntilSeen()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        Entity stalker = rig.Arrange(hero);
        Hunt hunt = rig.Step.HuntOf(hero.State.SourceCharacter.Id)!;
        hunt.Phase = HuntPhase.Following;
        Vector2 target = rig.Position(hero.State.Entity);
        (int x, int y) = TileOf(target);
        for (int dy = -2; dy <= 2; dy++)
        {
            rig.World.Chunks.Buildings.ForcePlaceStructure(x + 2, y + dy, StructureKind.StoneWall);
        }

        rig.Put(stalker, target + new Vector2(7f * Tile, 0f));
        rig.Run(1);
        rig.World.Simulation.Entities.GetComponent<StalkComponent>(stalker).UnseenSeconds.Should().BeGreaterThan(0f);

        rig.Run(30 * 20, until: () =>
        {
            hunt.FollowSeconds = 100f;
            return rig.World.Simulation.Entities.GetComponent<StalkComponent>(stalker).UnseenSeconds == 0f;
        });

        rig.World.Simulation.Entities.GetComponent<StalkComponent>(stalker).UnseenSeconds.Should().Be(0f);
    }

    [Fact]
    public void Leap_AFreshHeroStandingStill_IsToldFirstAndKeepsTwoThirdsOfTheirHealth()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        Entity stalker = rig.Arrange(hero);
        float full = rig.World.Simulation.Entities.GetHealth(hero.State.Entity).Max;

        (int sign, float lowest) = rig.WatchLeap(hero, stalker, onSign: static () => { });

        sign.Should().BeGreaterThanOrEqualTo(36, "the sign lasts at least a second and a fifth at 30 ticks a second");
        lowest.Should().BeLessThan(full, "one who stands still is struck");
        lowest.Should().BeGreaterThanOrEqualTo(full * 2f / 3f);
    }

    [Fact]
    public void Leap_AStepAsideInTheSign_FoilsIt()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        Entity stalker = rig.Arrange(hero);
        float full = rig.World.Simulation.Entities.GetHealth(hero.State.Entity).Max;
        Vector2 stood = rig.Position(hero.State.Entity);
        Vector2 toward = rig.Position(stalker) - stood;
        Vector2 aside = Vector2.Normalize(new Vector2(-toward.Y, toward.X)) * (3f * Tile);

        (int sign, float lowest) = rig.WatchLeap(hero, stalker, onSign: () => rig.Put(hero.State.Entity, stood + aside));

        sign.Should().BeGreaterThan(0);
        lowest.Should().Be(full);
    }

    [Fact]
    public void Leap_ABlowAtItInTheSign_FoilsIt()
    {
        Rig rig = new();
        Hero hero = rig.EnterFar(1UL);
        Entity stalker = rig.Arrange(hero);
        float full = rig.World.Simulation.Entities.GetHealth(hero.State.Entity).Max;

        (int sign, float lowest) = rig.WatchLeap(hero, stalker, onSign: () =>
        {
            HealthComponent health = rig.World.Simulation.Entities.GetHealth(stalker);
            rig.World.Simulation.Entities.SetHealth(stalker, new HealthComponent(health.Current - 1f, health.Max));
        });

        sign.Should().BeGreaterThan(0).And.BeLessThan(36);
        lowest.Should().Be(full);
    }

    private sealed record Hero(PlayerState State);

    private sealed class Rig
    {
        public Rig()
        {
            WorldDirectory directory = TestWorld.CreateDirectory(this.Sink, d => d);
            this.World = directory.Worlds.Single(w => w.WorldId == "underworld");
            this.Step = WorldProbe.Stalking(this.World)!;
        }

        public RecordingSink Sink { get; } = new();

        public AuthoritativeWorld World { get; }

        public StalkingStep Step { get; }

        private readonly List<Hero> _heroes = [];

        public Hero Enter(ulong connection, Vector2 position, Guid? character = null)
        {
            CharacterRecord record = new(
                character ?? Guid.NewGuid(), Guid.NewGuid(), $"Walker{connection}", 20, default, position.X, position.Y, 100f, 100f, 0, [],
                ManualClock.DefaultStart, WorldId: this.World.WorldId);
            _ = this.World.TryEnterWorld(connection, record);
            this.World.StepFixedTick();
            WorldProbe.Players(this.World).TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            this.Put(state!.Entity, position);
            Hero hero = new(state);
            _heroes.Add(hero);
            return hero;
        }

        public Hero EnterFar(ulong connection) => this.Enter(connection, this.FarGround());

        // Dry open ground farther from any way up than a hunt asks, with room to leap over.
        public Vector2 FarGround()
        {
            Vector2 start = this.World.DefaultSpawnWorldPosition;
            for (int ring = 5; ring < 60; ring++)
            {
                for (int turn = 0; turn < 16; turn++)
                {
                    float angle = turn * MathF.Tau / 16f;
                    Vector2 at = start + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (ring * 24f * Tile));
                    if (!this.Step.Ground.IsNearAscent(at, 90) && this.IsOpen(at))
                    {
                        return at;
                    }
                }
            }

            throw new InvalidOperationException("No open ground far from a way up.");
        }

        public Entity StalkerOf(Hero hero) => this.Step.StalkerOf(hero.State.SourceCharacter.Id);

        public Vector2 Position(Entity entity) => this.World.Simulation.Entities.GetTransform(entity).Position;

        public void Put(Entity entity, Vector2 position)
        {
            Transform2D transform = this.World.Simulation.Entities.GetTransform(entity);
            this.World.Simulation.Entities.SetTransform(entity, transform with { Position = position });
        }

        public List<Entity> Monsters()
        {
            List<Entity> monsters = [];
            ReadOnlySpan<int> slots = this.World.Simulation.Entities.GetPool<MonsterComponent>().EntitySlots;
            for (int i = 0; i < slots.Length; i++)
            {
                monsters.Add(this.World.Simulation.Entities.GetEntity(slots[i]));
            }

            return monsters;
        }

        public void Run(int ticks, Func<bool>? until = null)
        {
            for (int i = 0; i < ticks && until?.Invoke() != true; i++)
            {
                this.World.StepFixedTick();
                this.ClearOthers();
            }
        }

        // The one that follows, brought to leaping distance at the moment its target's light sinks.
        public Entity Arrange(Hero hero)
        {
            this.Run(WaitTicks, until: () => this.StalkerOf(hero) != Entity.Null);
            Entity stalker = this.StalkerOf(hero);
            stalker.Should().NotBe(Entity.Null);
            Vector2 target = this.Position(hero.State.Entity);
            Vector2 near = Enumerable.Range(0, 16)
                .Select(i => i * MathF.Tau / 16f)
                .Select(a => target + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * (4f * Tile)))
                .First(at => this.IsOpen(at) && this.IsOpen((at + target) / 2f) && AiSight.HasLineOfSight(this.World.Simulation, at, target));
            this.Put(stalker, near);
            Hunt hunt = this.Step.HuntOf(hero.State.SourceCharacter.Id)!;
            hunt.Phase = HuntPhase.Sinking;
            hunt.PhaseSeconds = 0f;
            hunt.HasSunkLight = true;
            return stalker;
        }

        // Runs one leap from the first tick of its sign to its end: how long the sign held, and the least health left.
        public (int SignTicks, float LowestHealth) WatchLeap(Hero hero, Entity stalker, Action onSign)
        {
            int sign = 0;
            bool isBegun = false;
            float lowest = this.World.Simulation.Entities.GetHealth(hero.State.Entity).Max;
            for (int i = 0; i < 150; i++)
            {
                this.World.StepFixedTick();
                this.ClearOthers();
                lowest = MathF.Min(lowest, this.World.Simulation.Entities.GetHealth(hero.State.Entity).Current);
                bool isBusy = this.World.Simulation.Entities.TryGetComponent(stalker, out AttackStateComponent attack) && attack.IsBusy;
                if (!isBusy)
                {
                    if (isBegun)
                    {
                        break;
                    }

                    continue;
                }

                isBegun = true;
                if (attack.Phase == AttackPhase.Windup)
                {
                    sign++;
                    if (sign == 1)
                    {
                        onSign();
                    }
                }
            }

            return (sign, lowest);
        }

        // Open, dry, unlit and of one height for three tiles around, so that nothing stops a leap.
        private bool IsOpen(Vector2 at)
        {
            int level = this.World.Chunks.Ground.PeekTile((int)MathF.Floor(at.X / Tile), (int)MathF.Floor(at.Y / Tile)).HeightLevel;
            for (int dy = -3; dy <= 3; dy++)
            {
                for (int dx = -3; dx <= 3; dx++)
                {
                    Vector2 near = at + (new Vector2(dx, dy) * Tile);
                    (int x, int y) = ((int)MathF.Floor(near.X / Tile), (int)MathF.Floor(near.Y / Tile));
                    if (this.Step.Lighting.IsLit(near) || !this.World.Chunks.NavGrid.IsWalkable(x, y) ||
                        this.World.Chunks.Ground.PeekTile(x, y).HeightLevel != level)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // Only the one that follows stays: the monsters of the spawner would turn every test into a fight.
        private void ClearOthers()
        {
            foreach (Entity monster in this.Monsters())
            {
                if (!_heroes.Exists(h => this.StalkerOf(h) == monster))
                {
                    this.World.Simulation.DespawnEntity(monster);
                }
            }
        }
    }
}
