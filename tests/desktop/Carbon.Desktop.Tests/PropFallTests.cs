// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Audio;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio.Playback;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Effects.Skills;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.World.Loot;
using Carbon.App.Rendering.World.Props;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Rendering;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A felled tree topples away from the hero and lands once, a rock breaks, a struck prop gives way in whole cells.</summary>
public sealed class PropFallTests
{
    private static readonly Vector2 s_fromWest = new(32f, 0f);
    private static readonly Vector2 s_fromEast = new(-32f, 0f);

    [Theory]
    [InlineData(32f, 0f, 1)]
    [InlineData(-32f, 0f, -1)]
    [InlineData(23f, 23f, 1)]
    [InlineData(23f, -23f, 1)]
    [InlineData(-23f, 23f, -1)]
    [InlineData(-23f, -23f, -1)]
    public void Side_StruckFromASide_FallsAwayFromTheHero(float x, float y, int side)
    {
        FallingProps.SideFor(new Vector2(x, y), wallLeft: false, wallRight: false, hash: 0u).Should().Be(side);
        FallingProps.SideFor(new Vector2(x, y), wallLeft: false, wallRight: false, hash: 1u).Should().Be(side);
    }

    [Theory]
    [InlineData(0f, 32f)]
    [InlineData(0f, -32f)]
    [InlineData(0f, 0f)]
    public void Side_StruckFromNorthOrSouthOrBySomebodyElse_IsTheTreesOwnEveryTime(float x, float y)
    {
        FallingProps.SideFor(new Vector2(x, y), false, false, 10u).Should().Be(1);
        FallingProps.SideFor(new Vector2(x, y), false, false, 11u).Should().Be(-1);
    }

    [Fact]
    public void Side_WallOnOneSide_FallsToTheOtherWhoeverStrikes()
    {
        FallingProps.SideFor(s_fromEast, wallLeft: true, wallRight: false, hash: 1u).Should().Be(1);
        FallingProps.SideFor(s_fromWest, wallLeft: false, wallRight: true, hash: 0u).Should().Be(-1);
        FallingProps.SideFor(s_fromWest, wallLeft: true, wallRight: true, hash: 0u).Should().Be(1, "with walls on both sides the blow decides");
    }

    [Fact]
    public void Tree_CracksAndLeansThenTopplesInSevenStepsAndLiesDownAtTheThud()
    {
        Degrees(PropFallKind.Tree, 0.05f).Should().BeApproximately(5f, 0.01f, "it cracks first");
        HashSet<int> steps = [];
        for (float t = 0.14f; t < 0.6f; t += 1f / 120f)
        {
            steps.Add((int)MathF.Round(Degrees(PropFallKind.Tree, t)));
        }

        steps.Count.Should().BeInRange(5, 7, "15 pictures a second over seven steps");
        Degrees(PropFallKind.Tree, 0.6f).Should().BeApproximately(88f, 0.01f);
        PropFallPose.ThudSeconds(PropFallKind.Tree).Should().Be(0.6f);
    }

    [Fact]
    public void Tree_LiesThenLeavesInTwoAlphaStepsBy867()
    {
        PropFallPose.Sample(PropFallKind.Tree, 0.7f, false).Opacity.Should().Be(1f);
        PropFallPose.Sample(PropFallKind.Tree, 0.76f, false).Opacity.Should().Be(0.66f);
        PropFallPose.Sample(PropFallKind.Tree, 0.83f, false).Opacity.Should().Be(0.33f);
        PropFallPose.Sample(PropFallKind.Tree, 0.87f, false).Opacity.Should().Be(0f);
        PropFallPose.EndSeconds(PropFallKind.YoungTree).Should().BeLessThan(PropFallPose.EndSeconds(PropFallKind.Tree));
    }

    [Fact]
    public void Bush_IsPressedToTwoFifthsIn80Ms()
    {
        PropFallPose.Sample(PropFallKind.Pressed, 0.08f, false).ScaleY.Should().BeApproximately(0.4f, 0.001f);
        PropFallPose.Sample(PropFallKind.Pressed, 0.08f, false).Radians.Should().Be(0f);
    }

    [Fact]
    public void ReducedMotion_NothingTiltsOrIsPressed_ItFadesAtTheEnd()
    {
        foreach (PropFallKind kind in (PropFallKind[])[PropFallKind.Tree, PropFallKind.YoungTree, PropFallKind.Pressed])
        {
            float end = PropFallPose.EndSeconds(kind);
            for (float t = 0f; t < end; t += 0.02f)
            {
                PropFallPose pose = PropFallPose.Sample(kind, t, reduceMotion: true);
                pose.Radians.Should().Be(0f);
                pose.ScaleY.Should().Be(1f);
            }

            PropFallPose.Sample(kind, end - 0.02f, true).Opacity.Should().BeInRange(0f, 0.2f);
        }
    }

    [Fact]
    public void StruckTrunk_IsTwoCellsAwayIn30Ms_SwingsOneBack_AndRestsBy150()
    {
        PropStrikeMotion.TrunkCells(0.03f).Should().Be(2);
        PropStrikeMotion.TrunkCells(0.09f).Should().Be(-1);
        PropStrikeMotion.TrunkCells(0.15f).Should().Be(0);
        PropStrikeMotion.CrownCells(0.06f).Should().Be(3, "the crown goes a cell further, 30 ms later");
        PropStrikeMotion.CrownCells(0.02f).Should().Be(0);
        PropStrikeMotion.RockCells(0.05f).Should().Be(1);
        PropStrikeMotion.RockCells(0.07f).Should().Be(0);
        PropStrikeMotion.BushScaleY(0.1f).Should().Be(0.9f);
        PropStrikeMotion.BushScaleY(0.13f).Should().Be(1f);
    }

    [Fact]
    public void Falls_TheNinthTakesTheOldestsPlace_AndEachTreeThudsOnce()
    {
        FallingProps falls = new();
        for (int i = 0; i < FallingProps.Capacity + 1; i++)
        {
            falls.Add(Tree(), i, 0, PropFallKind.Tree, 1);
        }

        falls.Count.Should().Be(8);
        falls[0].TileX.Should().Be(1);
        falls.Update(0.61f);
        int thuds = 0;
        while (falls.TryTakeThud(out _))
        {
            thuds++;
        }

        falls.Update(0.1f);
        falls.TryTakeThud(out _).Should().BeFalse();
        thuds.Should().Be(8);
        falls.Update(1f);
        falls.Count.Should().Be(0);
    }

    [Fact]
    public void Rock_HidesItsRubbleUntilItBreaks()
    {
        FallingProps falls = new();
        falls.Add(Tree(), 3, 4, PropFallKind.Rock, 1);

        falls.Hides(3, 4).Should().BeTrue();
        falls.Update(0.07f);
        falls.Hides(3, 4).Should().BeFalse();
    }

    [Fact]
    public void GreatRock_HidesItsRubbleUntilTheDustCoversIt()
    {
        FallingProps falls = new();
        falls.Add(Tree(), 3, 4, PropFallKind.Shatter, 1);

        falls.Update(GreatRockShatter.RubbleSeconds - 0.05f);
        falls.Hides(3, 4).Should().BeTrue();
        falls.Update(0.1f);
        falls.Hides(3, 4).Should().BeFalse();
        falls.Count.Should().Be(1, "its pieces are still leaving");
        falls.Update(GreatRockShatter.Seconds);
        falls.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void GreatRock_ComesApart_AndUnderReduceMotionLeavesAsAnyRock(bool reduceMotion, int shattering)
    {
        PropScene scene = new() { Feel = new(ScreenShake: true, ReduceMotion: reduceMotion) };

        scene.BreakGreatRock();

        scene.Presenter.Falls.Count.Should().Be(1);
        (scene.Presenter.Falls[0].Kind == PropFallKind.Shatter ? 1 : 0).Should().Be(shattering);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(0.2f)]
    [InlineData(0.5f)]
    public void GreatRock_BreaksWithoutAllocating(float age)
    {
        VectorArtLibrary art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!);
        MapProp rock = MapProp.Create(MapPropKind.GreatRock, new PropSite((0, 0), new Vector2(64f, 64f)), 21f, isSolid: true, default);
        using HeadlessGeometry geometry = new(1.5f);
        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, _ =>
        {
            geometry.Clear();
            GreatRockShatter.Draw(geometry.Batch, in rock, art, MineKind.Bog, age);
        });

        window.Bytes.Should().Be(0L);
    }

    [Fact]
    public void ChipColors_EveryKindOfPropGivesThree()
    {
        PropChipColors colors = new(VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
        foreach (MapPropKind kind in Enum.GetValues<MapPropKind>())
        {
            if (kind == MapPropKind.None)
            {
                continue;
            }

            for (int pick = 0; pick < 3; pick++)
            {
                colors.Of(kind, pick).A.Should().BeGreaterThan(150, $"{kind} colour {pick}");
            }

            colors.Of(kind, 0).Should().NotBe(colors.Of(kind, 1), $"{kind} has more than one colour");
        }

        colors.Of(MapPropKind.OakTree, 0).Should().NotBe(colors.Of(MapPropKind.IronVein, 0));
    }

    [Fact]
    public void ChipColors_AGreatRockTakesTheColoursOfItsMineAndNoOtherPropDoes()
    {
        PropChipColors colors = new(VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
        colors.UseMine(MineKind.Stone);
        ColorRgba stone = colors.Of(MapPropKind.GreatRock, 0);
        ColorRgba vein = colors.Of(MapPropKind.IronVein, 0);

        colors.UseMine(MineKind.Ember);

        colors.Of(MapPropKind.GreatRock, 0).Should().NotBe(stone);
        colors.Of(MapPropKind.IronVein, 0).Should().Be(vein);
    }

    [Fact]
    public void LastBlowOnATree_HoldsItsLogsUntilTheThudAndShakesTheViewThen()
    {
        PropScene scene = new();
        scene.Fell(TreeGrowthStage.Mature);
        scene.Step(0.3f);

        scene.Loot.Observe(scene.Logs, scene.Foot, 1.3f);
        scene.Presenter.Falls.Count.Should().Be(1);
        scene.Loot.IsHeld(PropScene.Log).Should().BeTrue("the tree is still in the air");
        scene.Impact.Trauma.Should().Be(0f);
        scene.Sink.DidNotReceive().OnTreeLanded(Arg.Any<Vector2>());

        scene.Step(0.4f);
        scene.Loot.Observe(scene.Logs, scene.Foot, 1.7f);
        scene.Loot.IsHeld(PropScene.Log).Should().BeFalse();
        scene.Impact.Trauma.Should().BeApproximately(0.18f, 0.001f);
        scene.Sink.Received(1).OnTreeLanded(Arg.Any<Vector2>());
    }

    [Fact]
    public void LastBlowOnARock_HoldsItsOreUntilItBreaks()
    {
        PropScene scene = new();
        scene.BreakRock();

        scene.Loot.Observe(scene.Logs, scene.Foot, 1.01f);
        scene.Loot.IsHeld(PropScene.Log).Should().BeTrue("the rock still stands");

        scene.Step(0.1f);
        scene.Loot.Observe(scene.Logs, scene.Foot, 1.1f);
        scene.Loot.IsHeld(PropScene.Log).Should().BeFalse();
    }

    [Fact]
    public void LastBlowOnATreeOnLow_ShowsNoFallAndIsHeardAtOnce()
    {
        PropScene scene = new();
        scene.Fell(TreeGrowthStage.Mature, low: true);

        scene.Presenter.Falls.Count.Should().Be(0);
        scene.Sink.Received(1).OnTreeLanded(Arg.Any<Vector2>());
    }

    [Fact]
    public void EightFallsAndTheirChips_AllocateNothingOverSixHundredFrames()
    {
        PropScene scene = new();
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;
        using HeadlessGeometry geometry = new(1.5f);
        void Frame()
        {
            geometry.Clear();
            scene.Feedback.Debris.Update(1f / 60f);
            scene.Presenter.Falls.Update(1f / 60f);
            while (scene.Presenter.Falls.TryTakeThud(out _))
            {
            }

            scene.Feedback.DrawDebrisParticles(geometry.Batch);
            for (int k = 0; k < scene.Presenter.Falls.Count; k++)
            {
                FallingProp fallen = scene.Presenter.Falls[k];
                PropFallPose pose = PropFallPose.Sample(fallen.Kind, fallen.Age, false);
                VectorPropRenderer.DrawFalling(geometry.Batch, fallen.Prop, art, pose.Radians, pose.ScaleY, 255);
            }
        }

        // Once through to warm up, then the same eight again.
        AllocationResult measured = default;
        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < FallingProps.Capacity; i++)
            {
                scene.Fell(TreeGrowthStage.Mature, dx: i);
            }

            AllocationWindow window = AllocationProbe.Start();
            for (int i = 0; i < 600; i++)
            {
                Frame();
            }

            measured = window.Stop(600);
        }

        measured.Bytes.Should().Be(0L, measured.ToString());
    }

    [Fact]
    public void ReducedMotion_ACastHoldsOnePose()
    {
        CastFrame early = CastFrame.At(Vector2.Zero, Vector2.UnitX, ActionAnimationKind.SpinSlash, 0.1f, reduceMotion: true);
        CastFrame late = CastFrame.At(Vector2.Zero, Vector2.UnitX, ActionAnimationKind.SpinSlash, 0.6f, reduceMotion: true);

        late.Seconds.Should().Be(early.Seconds);
    }

    [Fact]
    public void ReducedMotion_ABlowThrowsNoChipsAndTheTreeStillStandsInThePicture()
    {
        PropScene scene = new() { Feel = new ImpactFeelOptions(ReduceMotion: true) };
        using HeadlessGeometry geometry = new(1.5f);

        scene.Fell(TreeGrowthStage.Mature);
        scene.Step(0.1f);
        scene.Feedback.DrawDebrisParticles(geometry.Batch);

        geometry.VertexCount.Should().Be(0);
        scene.Presenter.Falls.Count.Should().Be(1);
        scene.Impact.Trauma.Should().Be(0f);
    }

    [Theory]
    [InlineData(StructureMaterial.Stone, "harvest_mine")]
    [InlineData(StructureMaterial.Metal, "harvest_mine")]
    [InlineData(StructureMaterial.Wood, "harvest_chop")]
    public void Wall_SoundsLikeWhatItIsBuiltOf(StructureMaterial material, string cue) =>
        WorldSoundCues.HarvestCue(PropCategory.Structure, MapPropKind.None, material).Should().Be(cue);

    [Fact]
    public void StruckWall_IsToldWhatItIsBuiltOfByTheServersCatalog()
    {
        PropScene scene = new(StructureCatalog.LoadEmbedded());

        scene.StrikeWall(StructureKind.StoneWall);

        scene.Sink.Received(1).OnPropImpact(Arg.Is<PropImpactEvent>(hit => hit.Material == StructureMaterial.Stone), false);
    }

    private static float Degrees(PropFallKind kind, float t) => PropFallPose.Sample(kind, t, false).Radians * 180f / MathF.PI;

    // A hero one tile west of the tree felled, in a real world.
    private sealed class PropScene
    {
        public const ulong Log = 900UL;

        private readonly IWorldReadModel _model;
        private readonly List<PropImpactEvent> _pending = [];
        private float _time = 1f;

        public PropScene(StructureCatalog? structures = null)
        {
            SubstituteWorldSession session = new();
            _model = session;
            ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
            session.Inner.ChunkWorld.Returns(world);
            session.Inner.LocalPlayerInterpolatedPosition.Returns(new Vector2(80f, 144f));
            session.Inner.Pose.Action.Returns(_ => this.Action);
            session.Inner.StructureDefinitions.Returns(structures);
            session.Inner.Events.When(x => x.DrainPropImpactEvents(Arg.Any<List<PropImpactEvent>>())).Do(call =>
            {
                call.Arg<List<PropImpactEvent>>().AddRange(_pending);
                _pending.Clear();
            });
            this.Presenter = new PropImpactPresenter(this.Feedback, this.Impact, null, this.Loot) { SoundSink = this.Sink };

            // Seen once before, so that a drop first seen later is not one that lay here already.
            this.Loot.Observe([], this.Foot, -5f);
        }

        public ActionState Action { get; set; } = ActionState.None;

        public Vector2 Foot { get; } = new(112f, 144f);

        public IReadOnlyList<RemoteEntityView> Logs =>
            [new RemoteEntityView { NetworkId = Log, Kind = EntityKind.LootDrop, Position = this.Foot }];

        public CombatFeedbackTracker Feedback { get; } = new();

        public ImpactPresenter Impact { get; } = new();

        public LootDropTracker Loot { get; } = new();

        public PropImpactPresenter Presenter { get; }

        public IWorldSoundSink Sink { get; } = Substitute.For<IWorldSoundSink>();

        public ImpactFeelOptions Feel { get; init; } = new(ScreenShake: true);

        public void Fell(TreeGrowthStage stage, bool low = false, int dx = 0)
        {
            PropSite site = new((3, 4), new Vector2(this.Foot.X + (dx * 32f), this.Foot.Y));
            MapProp tree = MapProp.Create(MapPropKind.OakTree, in site, 14f, isSolid: true, default) with { GrowthStage = stage };
            _pending.Add(new PropImpactEvent(
                3 + dx, 4, tree.WorldPosition, MapPropKind.OakTree, PropCategory.Flora, 40f, 0f, 620f, 1,
                IsDestroyed: true, WasTierBlocked: false, Previous: tree));
            this.Step(0f, low);
        }

        public void BreakRock()
        {
            MapProp rock = MapProp.Create(MapPropKind.IronVein, new PropSite((3, 4), this.Foot), 10f, isSolid: true, default);
            _pending.Add(new PropImpactEvent(
                3, 4, rock.WorldPosition, MapPropKind.IronVein, PropCategory.Mineral, 40f, 0f, 1250f, 2,
                IsDestroyed: true, WasTierBlocked: false, Previous: rock));
            this.Step(0f);
        }

        public void BreakGreatRock()
        {
            MapProp rock = MapProp.Create(MapPropKind.GreatRock, new PropSite((3, 4), this.Foot), 21f, isSolid: true, default);
            _pending.Add(new PropImpactEvent(
                3, 4, rock.WorldPosition, MapPropKind.GreatRock, PropCategory.Mineral, 40f, 0f, 1640f, 3,
                IsDestroyed: true, WasTierBlocked: false, Previous: rock));
            this.Step(0f);
        }

        public void StrikeWall(StructureKind wall)
        {
            _pending.Add(new PropImpactEvent(
                3, 4, this.Foot, MapPropKind.None, PropCategory.Structure, 40f, 100f, 400f, 1,
                IsDestroyed: false, WasTierBlocked: false, Structure: wall));
            this.Step(0f);
        }

        public void Step(float dt, bool low = false)
        {
            _time += dt;
            this.Presenter.Update(_model, _model, _model.Events, _model, new PropFrame(dt, _time, this.Feel, low));
        }
    }

    [Theory]
    [InlineData(MapPropKind.OakTree)]
    [InlineData(MapPropKind.IronVein)]
    public void LeavingProp_KeepsItsNotchOrCracks_ItsFlashAndAFlatShadow(MapPropKind kind)
    {
        VectorArtLibrary art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!);
        MapProp whole = MapProp.Create(kind, new PropSite((0, 0), new Vector2(64f, 64f)), 14f, isSolid: true, default);
        MapProp worn = whole with { Destructibility = whole.Destructibility with { CurrentDurability = 1f } };

        VertexColor[] Draw(MapProp prop, float radians, float flash)
        {
            using HeadlessGeometry geometry = new(1.5f);
            VectorPropRenderer.DrawFalling(geometry.Batch, in prop, art, radians, 1f, 255, flash);
            return geometry.Vertices.ToArray();
        }

        VertexColor[] plain = Draw(worn, 0f, 0f);
        VertexColor[] flashed = Draw(worn, 0f, 0.7f);
        VertexColor[] turned = Draw(worn, 1f, 0f);

        plain.Length.Should().BeGreaterThan(Draw(whole, 0f, 0f).Length, "the marks of its damage are drawn");
        flashed.Select(v => v.Color).Should().NotEqual(plain.Select(v => v.Color));

        // The contact shadow comes first and does not turn with the rest.
        turned[..8].Select(v => v.Position).Should().Equal(plain[..8].Select(v => v.Position));
        turned[^1].Position.Should().NotBe(plain[^1].Position);
    }

    [Fact]
    public void ChipColors_AfterTheArtIsLoadedAgain_AreTakenFromTheNewArt()
    {
        PropChipColors colors = new(null);
        ColorRgba plain = colors.Of(MapPropKind.OakTree, 0);

        colors.UseArt(VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!));

        colors.Of(MapPropKind.OakTree, 0).Should().NotBe(plain);
    }

    [Theory]
    [InlineData(0.5f, 1.5f)]
    [InlineData(0.75f, 1.5f)]
    [InlineData(1.5f, 1.5f)]
    public void KnockOfAStruckProp_IsAWholeCellNotAnArtPixel(float artPixel, float cell) =>
        PropStrikeMotion.CellWidth(artPixel).Should().Be(cell);

    // Frames a second, and how fast the swing's clock runs against the frames': a capture's swing is the slower one.
    [Theory]
    [InlineData(60f, 1f)]
    [InlineData(15f, 1f)]
    [InlineData(15f, 0.35f)]
    public void LastBlow_ShowsNothingBeforeTheBladeIsDrawnAtItsImpactKey(float framesPerSecond, float swingRate)
    {
        PropScene scene = new();
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackStyle.Overhead);
        float impact = HeroAttackPose.ImpactFraction(in timing);
        float dt = 1f / framesPerSecond;
        scene.Action = new ActionState(ActionAnimationKind.AxeChop, timing.Total, timing.Total, -Vector2.UnitX, 1U, 0);
        scene.Fell(TreeGrowthStage.Mature, dx: -1);
        int shownAt = -1;

        for (int frame = 0; frame < 200 && shownAt < 0; frame++)
        {
            bool heard = scene.Sink.ReceivedCalls().Any();
            scene.Loot.Observe(scene.Logs, scene.Foot, 1f + (frame * dt));
            if (scene.Action.Progress < impact)
            {
                heard.Should().BeFalse("no sound before the blade arrives");
                scene.Presenter.TryGetHit(2, 4, out _).Should().BeFalse("no flash or shake");
                scene.Feedback.LiveParticleCount.Should().Be(0, "no chip or break");
                CombatTextFeed.IsAlive(in scene.Feedback.Texts.FromOldest(CombatTextFeed.Capacity - 1)).Should().BeFalse("no number");
                scene.Presenter.Falls[0].Age.Should().BeNegative("the tree stands");
                scene.Loot.IsHeld(PropScene.Log).Should().BeTrue("no drop");
                scene.Presenter.Falls.IsHeld(2, 4).Should().BeTrue("so the new stump shows no bar over it");
            }
            else if (heard)
            {
                shownAt = frame;
            }

            scene.Action = scene.Action with { RemainingSeconds = scene.Action.RemainingSeconds - (dt * swingRate) };
            scene.Step(dt);
        }

        shownAt.Should().BeGreaterThan(0);
        ((shownAt - 1) * dt * swingRate).Should().BeLessThan(impact * timing.Total, "and it is not held longer than the first frame past it");
    }

    // The release of a held tree can be lost or never come: the list of the falling was full, or the queue gave its blow up.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LastBlowWhoseReleaseNeverComes_EndsByItself(bool fallsOverflow)
    {
        PropScene scene = new();
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackStyle.Overhead);
        scene.Action = new ActionState(ActionAnimationKind.AxeChop, timing.Total, timing.Total, -Vector2.UnitX, 1U, 0);
        scene.Fell(TreeGrowthStage.Mature, dx: -1);

        // The swing stays at its start, so the queue never releases the blow.
        for (int i = 0; fallsOverflow && i < FallingProps.Capacity; i++)
        {
            scene.Presenter.Falls.Add(Tree(), 20 + i, 0, PropFallKind.Tree, 1);
        }

        scene.Loot.Observe(scene.Logs, scene.Foot, 1f);
        for (int frame = 0; frame < 60; frame++)
        {
            scene.Step(1f / 60f);
            scene.Loot.Observe(scene.Logs, scene.Foot, 1f + (frame / 60f));
        }

        scene.Presenter.Falls.IsHeld(2, 4).Should().BeFalse("the tree leaves");
        scene.Loot.IsHeld(PropScene.Log).Should().BeFalse("the drop is shown after the bound");
    }

    // A dying monster that leaves while its blade is still awaited never says when it landed.
    [Fact]
    public void Death_WhoseLandingIsNeverTold_HoldsNothingAfterTheBound()
    {
        LootDropTracker loot = new();
        Vector2 spot = new(112f, 144f);
        RemoteEntityView[] first = [new RemoteEntityView { NetworkId = 1UL, Kind = EntityKind.LootDrop, Position = spot }];
        RemoteEntityView[] later = [first[0], new RemoteEntityView { NetworkId = 2UL, Kind = EntityKind.LootDrop, Position = spot }];
        loot.Observe([], spot, -5f);
        loot.Observe([], spot, 1f);

        loot.NoteDeath(77UL, spot, float.PositiveInfinity);
        loot.Observe(first, spot, 1.05f);
        loot.IsHeld(1UL).Should().BeTrue("the blade is awaited");

        loot.Observe(first, spot, 1.7f);
        loot.IsHeld(1UL).Should().BeFalse("the wait has an end of its own");

        loot.Observe(later, spot, 2f);
        loot.Observe(later, spot, 2.3f);
        loot.IsHeld(2UL).Should().BeFalse("nothing later at the same spot is held by it");
    }

    private static MapProp Tree() => MapProp.Create(MapPropKind.OakTree, new PropSite((0, 0), new Vector2(0f, 0f)), 14f, isSolid: true, default);
}
