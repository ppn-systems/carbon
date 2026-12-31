// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How a killed monster is shown: it waits for the blade, keeps what it stood in and holds its loot (prompt 185).</summary>
public sealed class DyingMonsterPresentationTests
{
    private const ulong Wolf = 42UL;
    private const ushort WolfRig = 103;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);

    [Fact]
    public void Kill_ByTheHeroSwingingStill_StandsUntilTheBladeAndThenStartsAtZero()
    {
        Scene scene = new();
        ActionState swing = new(ActionAnimationKind.SwordSlash, 0.4f, 0.4f, Vector2.UnitX, 3U, 0);
        StrikeImpactEvent kill = new(1, Wolf, new Vector2(100f, 100f), 50f, 40f, false, IsKilled: true, IsLocalAttacker: true, IsLocalVictim: false);
        scene.Impact.Step(in swing, Vector2.UnitX, [kill], 0f, default);
        scene.Impact.IsKillPending(Wolf).Should().BeTrue();

        MonsterDeathFrame standing = scene.Die(0f);

        (standing.HitFlash, standing.Push, standing.Opacity).Should().Be((0f, 0f, 1f), "it stands until the blow is presented");
        Reach(scene, swing);
        MonsterDeathFrame struck = scene.Die(0.15f);
        (struck.HitFlash, struck.Push).Should().Be((1f, MonsterDeathPose.PushUnits), "its death starts at 0 then");
    }

    [Fact]
    public void Kill_NotedAfterTheDeathWasSeen_StillStandsUntilTheBlade()
    {
        Scene scene = new();
        scene.Die(0f);
        ActionState swing = new(ActionAnimationKind.SwordSlash, 0.4f, 0.4f, Vector2.UnitX, 3U, 0);
        StrikeImpactEvent kill = new(1, Wolf, new Vector2(100f, 100f), 50f, 40f, false, IsKilled: true, IsLocalAttacker: true, IsLocalVictim: false);
        scene.Impact.Step(in swing, Vector2.UnitX, [kill], 0f, default);

        MonsterDeathFrame standing = scene.Die(0.016f);

        (standing.HitFlash, standing.Push).Should().Be((0f, 0f), "the blade has not arrived");
        Reach(scene, swing);
        MonsterDeathFrame struck = scene.Die(0.15f);
        (struck.HitFlash, struck.Push).Should().Be((1f, MonsterDeathPose.PushUnits));
    }

    [Fact]
    public void Pose_OfAMonsterKilledInTheAir_IsNotAWalk()
    {
        RemoteEntityView running = new Scene().Monster with { Velocity = new Vector2(60f, 0f) };
        _ = s_art.TryGetMonster(WolfRig, out CompiledVectorRig? rig);

        MonsterClip.Of(in running, rig!, 1f, height: 0f).Clip.Should().Be(MonsterClip.Walk);
        FallenPose.Caught(in running, rig!, new FigureAnimator(), 1f, reduceMotion: false, height: 14f)
            .Clip.Should().Be("idle");
    }

    [Fact]
    public void Kill_ByAnother_StartsAtOnce()
    {
        Scene scene = new();

        scene.Die(0f).HitFlash.Should().Be(1f);
    }

    [Fact]
    public void Death_WithReducedFlashes_ShowsAThirdOfTheWhite()
    {
        Scene scene = new() { Feel = new ImpactFeelOptions(ScreenShake: false, ReduceFlashes: true, ReduceMotion: false) };

        scene.Die(0f).HitFlash.Should().BeApproximately(0.35f, 0.001f);
    }

    [Fact]
    public void Death_InTheAir_KeepsItsHeight()
    {
        Scene scene = new() { JumpHeight = 14f };

        scene.Die(0.5f);

        scene.Presenter.FootingOf(0).Jump.Should().Be(14f);
    }

    [Fact]
    public void Death_InWater_KeepsItsWadeDepthAndThrowsSpray()
    {
        Scene scene = new();
        scene.Position = scene.FindWater();
        WadingRenderer.Wade alive = ActorFooting.Remote(scene.World, scene.Monster, s_art).Wade;

        scene.Die(0f);
        scene.Die(0.3f);

        alive.IsWading.Should().BeTrue();
        scene.Presenter.FootingOf(0).Wade.Should().Be(alive);
        scene.Dust.Count.Should().BeGreaterThan(0, "it lands with a splash");
    }

    [Fact]
    public void Drop_OfAMonsterStillFalling_IsHeldUntilItLands()
    {
        LootDropTracker loot = new();
        RemoteEntityView drop = new(9UL, EntityKind.LootDrop, "Pelt", new Vector2(110f, 100f), Vector2.Zero, 4f, 0f, 0f);
        loot.NoteDeath(Wolf, new Vector2(100f, 100f), landsAt: 2.3f);

        loot.Observe([drop], Vector2.Zero, 2f);

        loot.IsHeld(drop.NetworkId).Should().BeTrue();
        loot.Observe([drop], Vector2.Zero, 2.31f);
        loot.IsHeld(drop.NetworkId).Should().BeFalse();
    }

    [Fact]
    public void Drop_SeenAMomentBeforeItsDeathIsKnown_IsStillHeld_AndAnOldOneIsNot()
    {
        LootDropTracker loot = new();
        RemoteEntityView old = new(8UL, EntityKind.LootDrop, "Bone", new Vector2(108f, 100f), Vector2.Zero, 4f, 0f, 0f);
        RemoteEntityView early = new(9UL, EntityKind.LootDrop, "Pelt", new Vector2(110f, 100f), Vector2.Zero, 4f, 0f, 0f);
        loot.Observe([old], Vector2.Zero, 1f);
        loot.Observe([old, early], Vector2.Zero, 3f);
        loot.IsHeld(early.NetworkId).Should().BeTrue("what threw it may only be known a frame later");

        loot.NoteDeath(Wolf, new Vector2(100f, 100f), landsAt: 3.3f);
        loot.Observe([old, early], Vector2.Zero, 3.02f);

        loot.IsHeld(early.NetworkId).Should().BeTrue();
        loot.IsHeld(old.NetworkId).Should().BeFalse();
    }

    // Lets the swing come to its contact picture.
    private static void Reach(Scene scene, ActionState swing)
    {
        ActionState struck = swing with { RemainingSeconds = 0.2f };
        scene.Impact.Step(in struck, Vector2.UnitX, [], 0f, default);
    }

    private sealed class Scene
    {
        private readonly IWorldReadModel _model;
        private readonly IWorldSession _inner;
        private readonly List<DyingMonsterView> _dying;
        private readonly JumpDustVfx _dust = new();

        public Scene()
        {
            SubstituteWorldSession session = new();
            ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
            session.Inner.ChunkWorld.Returns(world);
            session.Inner.LocalPlayerInterpolatedPosition.Returns(Vector2.Zero);
            _model = session;
            _inner = session.Inner;
            _dying = session.Dying;
            this.Presenter = new DyingMonsterPresenter(s_art, new FigureAnimator(), _dust);
        }

        public DyingMonsterPresenter Presenter { get; }

        public ImpactPresenter Impact { get; } = new();

        public ImpactFeelOptions Feel { get; init; }

        public float JumpHeight { get; init; }

        public Vector2 Position { get; set; } = new(100f, 100f);

        public IWorldReadModel World => _model;

        public JumpDustVfx Dust => _dust;

        public RemoteEntityView Monster =>
            new(Wolf, EntityKind.Monster, "wolf", this.Position, Vector2.Zero, 9f, 0f, 40f, ArchetypeId: WolfRig, JumpHeight: this.JumpHeight);

        public MonsterDeathFrame Die(float elapsed)
        {
            _dying.Clear();
            _dying.Add(new DyingMonsterView(this.Monster, elapsed));
            this.Presenter.Collect(_model, this.Impact, this.Feel, low: false, animTime: elapsed);
            return this.Presenter.FrameOf(0);
        }

        public Vector2 FindWater()
        {
            for (int x = -600; x < 600; x += 3)
            {
                for (int y = -600; y < 600; y += 3)
                {
                    float tile = _inner.ChunkWorld.TileSize;
                    Vector2 at = new((x + 0.5f) * tile, (y + 0.5f) * tile);
                    if (WadingRenderer.Resolve(_inner.ChunkWorld, at, 35f, 9f).IsWading)
                    {
                        return at;
                    }
                }
            }

            return Vector2.Zero;
        }
    }
}
