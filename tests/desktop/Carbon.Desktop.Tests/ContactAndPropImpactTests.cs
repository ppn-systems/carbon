// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Blows wait for the blade, the hero's own blow on a prop is told apart, and a struck monster gives way.</summary>
public sealed class ContactAndPropImpactTests
{
    private const ulong Hero = 7UL;
    private const ulong Slime = 42UL;
    private const float Dt = 1f / 60f;

    private static readonly HeroAttackTiming s_chop = HeroAttackTiming.For(HeroAttackStyle.Overhead);

    private static ActionState Swing(ActionAnimationKind kind, float progress) =>
        new(kind, s_chop.Total, s_chop.Total * (1f - progress), Vector2.UnitX, 3U, 0);

    [Fact]
    public void Queue_NineBlows_HoldsEightAndTheOneDueSoonestGivesWay()
    {
        ContactQueue<int> queue = new();
        for (int i = 0; i < ContactQueue<int>.Capacity; i++)
        {
            // The further the swing, the sooner the blow is due.
            ActionState further = Swing(ActionAnimationKind.AxeChop, 0.3f - (i * 0.02f));
            queue.Add(i, in further, ownBlow: true);
        }

        ActionState starting = Swing(ActionAnimationKind.AxeChop, 0f);
        queue.Add(99, in starting, ownBlow: true);

        queue.Count.Should().Be(8);
        ActionState over = ActionState.None;
        queue.Follow(in over);
        List<int> shown = [];
        while (queue.TryTakeDue(out int item))
        {
            shown.Add(item);
        }

        shown.Should().BeEquivalentTo([99, 1, 2, 3, 4, 5, 6, 7], "the blow due soonest, 0, made room");
        queue.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(ActionAnimationKind.AxeChop, true)]
    [InlineData(ActionAnimationKind.PickaxeMine, true)]
    [InlineData(ActionAnimationKind.SwordSlash, true)]
    [InlineData(ActionAnimationKind.BowShot, false)]
    [InlineData(ActionAnimationKind.StaffCast, false)]
    [InlineData(ActionAnimationKind.FlameBurst, false)]
    public void Wait_IsUntilTheImpactKey_AndOnlyForAMeleeSwing(ActionAnimationKind kind, bool waits)
    {
        float wait = ContactQueue<int>.SecondsUntilContact(Swing(kind, 0f), ownBlow: true);

        // The anticipation has its own limit; a blow waits for the impact key, which the overhead reaches later than that.
        wait.Should().BeInRange(0f, HeroAttackTiming.MaxContactSeconds);
        (wait > 0f).Should().Be(waits);
        ContactQueue<int>.SecondsUntilContact(Swing(kind, 0f), ownBlow: false).Should().Be(0f, "others are shown as they arrive");
        ContactQueue<int>.SecondsUntilContact(Swing(kind, 0.9f), ownBlow: true).Should().Be(0f, "contact has passed");
    }

    [Fact]
    public void Blow_OfTheHero_WaitsForContactAndHoldsTheSwing_ForLongerOnTheLast()
    {
        Scene scene = new();
        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0f));
        scene.Strike(scene.Tile(1, 0));

        scene.Step(0.05f);
        scene.Sink.DidNotReceive().OnPropImpact(in Arg.Any<PropImpactEvent>(), Arg.Any<bool>());
        scene.Presenter.TryGetHit(scene.X + 1, scene.Y, out _).Should().BeFalse("nothing moves before the blade arrives");

        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0.4f));
        scene.Step(0.1f);
        scene.Sink.Received(1).OnPropImpact(in Arg.Any<PropImpactEvent>(), true);
        scene.Presenter.TryGetHit(scene.X + 1, scene.Y, out _).Should().BeTrue();
        scene.Feedback.LiveParticleCount.Should().BePositive();
        scene.Impact.IsFrozen.Should().BeTrue();
        scene.Impact.HeldSeconds.Should().Be(PropImpactPresenter.HoldSeconds);

        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0f) with { ComboStep = 1 });
        scene.Strike(scene.Tile(1, 0) with { IsDestroyed = true });
        scene.Step(0.05f);
        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0.4f) with { ComboStep = 1 });
        scene.Step(0.2f);
        scene.Impact.HeldSeconds.Should().Be(PropImpactPresenter.LastHoldSeconds);
    }

    [Fact]
    public void Blow_OfANeighbourOnTheNextTileBehindTheHero_IsNotTheHeros()
    {
        Scene scene = new();
        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0.5f));
        scene.Strike(scene.Tile(-1, 0));

        scene.Step(Dt);

        scene.Sink.Received(1).OnPropImpact(in Arg.Any<PropImpactEvent>(), false);
        scene.Impact.IsFrozen.Should().BeFalse();
    }

    [Fact]
    public void Blow_TwoChangesInOneSwing_OnlyTheFirstInReachAndAimedIsTheHeros()
    {
        Scene scene = new();
        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0.6f));
        scene.Strike(scene.Tile(0, -1), scene.Tile(3, 0), scene.Tile(1, 0), scene.Tile(1, 1));

        scene.Step(Dt);

        List<bool> own = [];
        foreach (NSubstitute.Core.ICall call in scene.Sink.ReceivedCalls())
        {
            own.Add((bool)call.GetArguments()[1]!);
        }

        own.Should().HaveCount(4);
        own.FindAll(o => o).Should().ContainSingle();
        ((PropImpactEvent)LastOwn(scene.Sink)).TileX.Should().Be(scene.X + 1, "the tile above is aside the aim, three tiles away is out of reach");
    }

    [Theory]
    [InlineData(ActionAnimationKind.Pour)]
    [InlineData(ActionAnimationKind.Reach)]
    [InlineData(ActionAnimationKind.Hammer)]
    public void Blow_OfOthersBesideAnActOfTheHero_IsNotTheHeros(ActionAnimationKind act)
    {
        Scene scene = new();
        scene.Swing(Swing(act, 0.5f));
        scene.Strike(scene.Tile(1, 0));

        scene.Step(Dt);

        scene.Sink.Received(1).OnPropImpact(in Arg.Any<PropImpactEvent>(), false);
    }

    [Fact]
    public void Blow_OfOthers_ShowsItsNumberAtOnce_AndAWallShowsNone()
    {
        Scene scene = new();
        scene.Strike(scene.Tile(1, 0), scene.Tile(2, 0) with { Category = PropCategory.Structure });

        scene.Step(Dt);

        int numbers = 0;
        for (int i = 0; i < CombatTextFeed.Capacity; i++)
        {
            numbers += CombatTextFeed.IsAlive(in scene.Feedback.Texts.FromOldest(i)) ? 1 : 0;
        }

        numbers.Should().Be(1);
    }

    [Fact]
    public void Monster_HitByTheHero_IsPushedFromContact_HomeAfterTheWindow()
    {
        ImpactPresenter presenter = new();
        StrikeImpactEvent hit = new(Hero, Slime, new Vector2(30f, 0f), 5f, 50f, false, false, IsLocalAttacker: true, IsLocalVictim: false);
        presenter.Step(default, Vector2.UnitX, [hit], Dt, ImpactFeelOptions.Default);
        RemoteEntityView slime = new(Slime, EntityKind.Monster, "slime", new Vector2(30f, 0f), Vector2.Zero, 8f, 40f, 50f);

        RemoteEntityView struck = StruckFigure.Of(in slime, presenter.RecoilFor(Slime));
        struck.HitFlashRemaining.Should().BeApproximately(HurtWindow.Seconds, 1e-5f);
        Push(struck).Should().Be(0f, "the push starts where the figure stands");

        for (int i = 0; i < 4; i++)
        {
            presenter.Step(default, Vector2.UnitX, [], MonsterHurtPose.PeakTime / 4f, ImpactFeelOptions.Default);
        }

        Push(StruckFigure.Of(in slime, presenter.RecoilFor(Slime))).Should().BeApproximately(MonsterHurtPose.PeakOffset, 0.01f);
        MonsterHurtPose.Sample(MonsterHurtPose.PeakTime, 0.4f).Offset.Should().BeApproximately(1.6f, 0.001f, "a boss takes 40 %");

        presenter.Step(default, Vector2.UnitX, [], 0.2f, ImpactFeelOptions.Default);
        presenter.RecoilFor(Slime).Should().Be(0f);
        StruckFigure.Of(in slime, presenter.RecoilFor(Slime)).HitFlashRemaining.Should().Be(0f);
    }

    [Fact]
    public void Monster_WithReducedMotion_StillGivesWayToTheBlow()
    {
        ImpactPresenter presenter = new();
        StrikeImpactEvent hit = new(Hero, Slime, Vector2.Zero, 5f, 50f, false, false, IsLocalAttacker: true, IsLocalVictim: false);
        presenter.Step(default, Vector2.UnitX, [hit], Dt, new ImpactFeelOptions(ReduceMotion: true));
        RemoteEntityView slime = new(Slime, EntityKind.Monster, "slime", Vector2.Zero, Vector2.Zero, 8f, 40f, 50f);

        StruckFigure.Of(in slime, presenter.RecoilFor(Slime)).HitFlashRemaining.Should().BeApproximately(HurtWindow.Seconds, 1e-5f);
        presenter.FlashFor(Slime).Should().BePositive();
    }

    private static float Push(in RemoteEntityView remote) =>
        remote.HitFlashRemaining <= 0f ? 0f : MonsterHurtPose.Sample(HurtWindow.Seconds - remote.HitFlashRemaining, 1f).Offset;

    private static object LastOwn(IWorldSoundSink sink)
    {
        foreach (NSubstitute.Core.ICall call in sink.ReceivedCalls())
        {
            if ((bool)call.GetArguments()[1]!)
            {
                return call.GetArguments()[0]!;
            }
        }

        throw new InvalidOperationException("no own blow");
    }

    // A hero in the middle of a tile of a real world, aiming east.
    [Fact]
    public void Blow_StillOnItsWay_LeavesThePropAsItWasBeforeIt()
    {
        Scene scene = new();
        MapProp before = MapProp.Create(MapPropKind.OakTree, new PropSite((5, 4), new Vector2(176f, 144f)), 14f, isSolid: true, default);
        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0f));
        scene.Strike(scene.Tile(1, 0) with { Previous = before });

        scene.Step(0.05f);
        scene.Presenter.TryGetUnstruck(scene.X + 1, scene.Y, out MapProp standing).Should().BeTrue();
        standing.Should().Be(before);

        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0.4f));
        scene.Step(0.1f);
        scene.Presenter.TryGetUnstruck(scene.X + 1, scene.Y, out _).Should().BeFalse("the blade has arrived");
    }

    [Fact]
    public void Clear_ForgetsTheBlowThatStillWaits()
    {
        Scene scene = new();
        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0f));
        scene.Strike(scene.Tile(1, 0));
        scene.Step(0.05f);

        scene.Presenter.Clear();
        scene.Step(0.2f);

        scene.Sink.DidNotReceive().OnPropImpact(in Arg.Any<PropImpactEvent>(), Arg.Any<bool>());
    }

    [Fact]
    public void Tree_OnLow_IsHeardBreakingWithTheAxeNotBeforeIt()
    {
        Scene scene = new() { Low = true };
        MapProp tree = MapProp.Create(MapPropKind.OakTree, new PropSite((5, 4), new Vector2(176f, 144f)), 14f, isSolid: true, default);
        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0f));
        scene.Strike(scene.Tile(1, 0) with { IsDestroyed = true, Previous = tree });

        scene.Step(0.05f);
        scene.Sink.DidNotReceive().OnTreeLanded(Arg.Any<Vector2>());

        scene.Swing(Swing(ActionAnimationKind.AxeChop, 0.4f));
        scene.Step(0.1f);
        scene.Sink.Received(1).OnTreeLanded(tree.WorldPosition);
    }

    private sealed class Scene
    {
        private readonly IWorldReadModel _model;
        private readonly List<PropImpactEvent> _pending = [];
        private ActionState _action = ActionState.None;

        public Scene()
        {
            SubstituteWorldSession session = new();
            _model = session;
            ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
            float size = world.TileSize;
            session.Inner.ChunkWorld.Returns(world);
            session.Inner.LocalPlayerInterpolatedPosition.Returns(new Vector2((this.X + 0.5f) * size, (this.Y + 0.5f) * size));
            session.Inner.Pose.AimDirection.Returns(Vector2.UnitX);
            session.Inner.Pose.Action.Returns(_ => _action);
            session.Inner.Events.When(x => x.DrainPropImpactEvents(Arg.Any<List<PropImpactEvent>>())).Do(call =>
            {
                call.Arg<List<PropImpactEvent>>().AddRange(_pending);
                _pending.Clear();
            });
            this.Impact = new ImpactPresenter();
            this.Presenter = new PropImpactPresenter(this.Feedback, this.Impact, null, new LootDropTracker()) { SoundSink = this.Sink };
        }

        public int X { get; } = 4;

        public int Y { get; } = 4;

        public CombatFeedbackTracker Feedback { get; } = new();

        public ImpactPresenter Impact { get; }

        public PropImpactPresenter Presenter { get; }

        public IWorldSoundSink Sink { get; } = Substitute.For<IWorldSoundSink>();

        public PropImpactEvent Tile(int dx, int dy) => new(
            this.X + dx, this.Y + dy, new Vector2((this.X + dx) * 32f, (this.Y + dy) * 32f), MapPropKind.OakTree, PropCategory.Flora,
            40f, 500f, 620f, 1, IsDestroyed: false, WasTierBlocked: false);

        public void Swing(ActionState action) => _action = action;

        public void Strike(params PropImpactEvent[] impacts) => _pending.AddRange(impacts);

        public bool Low { get; init; }

        public void Step(float dt) => this.Presenter.Update(_model, _model, _model.Events, _model, new PropFrame(dt, 1f, Low: this.Low));
    }
}
