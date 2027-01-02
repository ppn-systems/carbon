// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.Rendering.World.Actors.Clouds;
using Carbon.App.Rendering.World.Actors.Motion;
using Carbon.App.Rendering.World.Loot;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Whoever flies stands on a small cloud (prompt 450): the pose, the cloud's start and end, and who gets one.</summary>
public sealed class FlightCloudTests
{
    private const float ArtPixel = 1.54f;
    private const float Flight = CreativeColliders.FlightVisualHeight;
    private const float Frame = 1f / 60f;
    private const ulong Other = 41UL;
    private const float ServerTick = 1f / 30f;

    private static readonly Vector2 s_soles = new(200f, 300f);
    private static readonly Vector2 s_north = new(0f, -435f);

    // The look of StillWorld's hero, kept here: a test world is too dear to build for every frame drawn.
    private static readonly CharacterLook s_look = new(1, 0, [1, 1]);

    [Theory]
    [InlineData(435f, 0f)]
    [InlineData(-200f, 0f)]
    [InlineData(0f, -435f)]
    [InlineData(0f, 0f)]
    public void Pose_OfAFlyer_NeverWalksAndKeepsNoWalkingLegs(float x, float y)
    {
        FigureAnimator animator = new();
        CompiledVectorRig rig = HeroArt.Library.DefaultCharacterRig!;
        rig.TryGetAnimation("walk", out CompiledVectorAnimation? walk).Should().BeTrue();
        Vector2 velocity = new(x, y);

        FigureFrame frame = default;
        for (int i = 0; i < 20; i++)
        {
            frame = animator.Pose(new FigureMoment(Other, rig, "walk", i * Frame, false, velocity, i * Frame)
            {
                Facing = Vector2.UnitX,
                Flying = true,
                LegsClip = walk,
            });
        }

        frame.Clip.Should().Be("idle");
        frame.Layers.LegsClip.Should().BeNull();
        frame.Layers.LegSwing.Should().BeOneOf(0f, 1f);
        Math.Sign(frame.Layers.LeanRadians).Should().Be(Math.Sign(x), "a flyer leans into its way");
    }

    [Fact]
    public void Pose_OfAFlyer_LeansFurtherTheFasterItGoes()
    {
        FigureAnimator animator = new();
        CompiledVectorRig rig = HeroArt.Library.DefaultCharacterRig!;

        float Lean(float speed) => animator.Pose(new FigureMoment(Other, rig, "idle", 0f, false, new Vector2(speed, 0f), 0f)
        {
            Facing = Vector2.UnitX,
            Flying = true,
        }).Layers.LeanRadians;

        Lean(0f).Should().Be(0f);
        Lean(400f).Should().BeGreaterThan(Lean(100f)).And.BeGreaterThan(0f);
        Lean(2000f).Should().BeApproximately(Lean(900f), 1e-5f, "the lean stops growing at the flight speed");
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-435f)]
    public void Drawn_OwnFlyer_StandsAsOnTheGround(float speed)
    {
        // With motion reduced the cloud holds still and neither bobs, so the figure over it is the one drawn on the ground.
        ImpactFeelOptions feel = ImpactFeelOptions.Default with { ReduceMotion = true };
        List<VertexColor[]> flying = DrawOwn(new Vector2(0f, speed), flying: true, Flight, feel, lifted: 0f);
        List<VertexColor[]> standing = DrawOwn(Vector2.Zero, flying: false, 0f, feel, lifted: Flight);

        ShouldStandAs(flying, standing);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-435f)]
    public void Drawn_RemoteFlyer_StandsAsOnTheGround(float speed)
    {
        ImpactFeelOptions feel = ImpactFeelOptions.Default with { ReduceMotion = true };
        StillWorld world = new();
        WorldActorRenderer actors = new(HeroArt.Library, new LootDropTracker());
        Vector2 position = world.LocalPlayerInterpolatedPosition;
        List<VertexColor[]> flying = [];
        WorldActorRenderer ground = new(HeroArt.Library, new LootDropTracker());
        List<VertexColor[]> standing = [];
        for (int i = 0; i < 90; i++)
        {
            // Up from the ground over one server tick, as a flight starts, and then held.
            float height = Math.Min(Flight, Flight * i * Frame / ServerTick);
            flying.Add(DrawRemote(actors, world, Body(position, new Vector2(0f, speed), height), 1f + (i * Frame), feel));
            RemoteEntityView grounded = Body(position - new Vector2(0f, Flight), Vector2.Zero, 0f);
            standing.Add(DrawRemote(ground, world, grounded, 1f + (i * Frame), feel));
        }

        actors.Clouds.Presence(Other).Should().Be(1f);
        ShouldStandAs(flying, standing);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(1000)]
    public void Drawn_RemoteJump_NeverShowsACloud(int framesPerSecond)
    {
        StillWorld world = new();
        WorldActorRenderer actors = new(HeroArt.Library, new LootDropTracker());
        float step = 1f / framesPerSecond;

        // Several jumps in a row, started at different places between two ticks of the server.
        for (int jump = 0; jump < 6; jump++)
        {
            float begins = 1f + (jump * 0.8f) + (jump * 0.0057f);
            for (float t = 0f; t < 0.7f; t += step)
            {
                RemoteEntityView body = Body(world.LocalPlayerInterpolatedPosition, Vector2.Zero, Arc(t - (jump * 0.0057f)));
                _ = DrawRemote(actors, world, body, begins + t, ImpactFeelOptions.Default);

                actors.Clouds.Presence(Other).Should().Be(0f, "jump {0} is no flight at {1:F3} s", jump, t);
            }
        }
    }

    [Theory]
    [InlineData(24)]
    [InlineData(60)]
    [InlineData(144)]
    public void Drawn_RemoteFlight_GathersAndComesApart(int framesPerSecond)
    {
        StillWorld world = new();
        WorldActorRenderer actors = new(HeroArt.Library, new LootDropTracker());
        float step = 1f / framesPerSecond;
        float time = 1f;
        List<float> presence = [];

        void Run(float seconds, float height)
        {
            for (float t = 0f; t < seconds; t += step)
            {
                time += step;
                _ = DrawRemote(actors, world, Body(world.LocalPlayerInterpolatedPosition, Vector2.Zero, height), time, ImpactFeelOptions.Default);
                presence.Add(actors.Clouds.Presence(Other));
            }
        }

        Run(0.2f, 0f);
        presence.Should().OnlyContain(p => p == 0f);

        presence.Clear();
        Run(FlightCloudLook.SettleSeconds + FlightCloudLook.GatherSeconds + 0.15f, Flight);
        presence[0].Should().Be(0f, "the height has not rested yet");
        presence.Should().BeInAscendingOrder();
        presence[^1].Should().Be(1f);
        actors.Clouds.IsAloft(Other).Should().BeTrue();

        presence.Clear();
        Run(FlightCloudLook.PartSeconds + 0.1f, 0f);
        presence[0].Should().BeInRange(0.5f, 0.999f, "it comes apart rather than vanishing");
        presence.Should().BeInDescendingOrder();
        presence[^1].Should().Be(0f);
        actors.Clouds.Count.Should().Be(0, "nothing is kept of a flight that is over");
    }

    [Fact]
    public void Drawn_RemoteFlyerWhoDies_LosesTheCloudAtOnce()
    {
        StillWorld world = new();
        WorldActorRenderer actors = new(HeroArt.Library, new LootDropTracker());
        RemoteEntityView flyer = Body(world.LocalPlayerInterpolatedPosition, Vector2.Zero, Flight);
        for (int i = 0; i < 40; i++)
        {
            _ = DrawRemote(actors, world, flyer, 1f + (i * Frame), ImpactFeelOptions.Default);
        }

        actors.Clouds.Presence(Other).Should().BeGreaterThan(0f);

        _ = DrawRemote(actors, world, flyer with { CurrentHealth = 0f }, 1f + (40 * Frame), ImpactFeelOptions.Default);

        actors.Clouds.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(0.3f, 0f)]
    [InlineData(1f, 0f)]
    [InlineData(Frame, 5000f)]
    public void Step_AfterAGapOrALeapInFlight_KeepsTheCloudWithNoSecondTakeOff(float gap, float leap)
    {
        FlightClouds clouds = Flown(out float time, s_north);
        Vector2 soles = s_soles + new Vector2(leap, 0f);

        CloudScene there = clouds.Step(Other, true, soles, new Vector2(435f, 0f), time + gap, ImpactFeelOptions.Default, plain: false);

        (there.Presence, there.Dip, there.Bank, there.GustAge).Should().Be((1f, 0f, 0f, -1f));
        there.Age.Should().BeGreaterThanOrEqualTo(FlightCloudLook.ForgetSeconds, "no take-off is played again");
        clouds.Knees(Other, time + gap, reduceMotion: false).Should().Be(0f);
        there.Stretch.X.Should().BeApproximately(-1f, 1e-3f, "the tail is at rest along the new way, with no whip");
        there.Stretch.Y.Should().BeApproximately(0f, 1e-3f);
        there.Wisps.Count.Should().Be(0, "no wisp from before is kept");
    }

    [Fact]
    public void Drawn_RemoteFlyerOutOfViewForAMoment_KeepsTheCloud()
    {
        StillWorld world = new();
        WorldActorRenderer actors = new(HeroArt.Library, new LootDropTracker());
        RemoteEntityView flyer = Body(world.LocalPlayerInterpolatedPosition, Vector2.Zero, Flight);
        for (int i = 0; i < 60; i++)
        {
            _ = DrawRemote(actors, world, flyer, 1f + (i * Frame), ImpactFeelOptions.Default);
        }

        _ = DrawRemote(actors, world, flyer, 1f + (60 * Frame) + 0.3f, ImpactFeelOptions.Default);

        actors.Clouds.Presence(Other).Should().Be(1f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Footing_OfTheOwnFlyer_HoldsStillWithMotionReduced(bool reduceMotion)
    {
        StillWorld world = new() { IsLocalPlayerFlying = true, LocalPlayerJumpHeight = Flight };
        world.StandHero(world.LocalPlayerInterpolatedPosition);
        FigureViews views = world.Figures();
        HeroViews own = world.Own();
        List<float> heights = [];
        for (int i = 0; i < 60; i++)
        {
            ActorFooting.TryLocal(views, own, world.LocalPlayer, HeroArt.Library, false, i * Frame, out ActorFooting footing, reduceMotion)
                .Should().BeTrue();
            heights.Add(footing.Jump);
        }

        (heights.Max() - heights.Min() > 1f).Should().Be(!reduceMotion);
    }

    [Fact]
    public void Prune_ForgetsAFigureThatIsNoLongerDrawn()
    {
        FlightClouds clouds = Flown(out float time, Vector2.Zero);

        clouds.Prune(time + 1f);
        clouds.Count.Should().Be(1);

        clouds.Prune(time + FlightCloudLook.ForgetSeconds + 0.1f);
        clouds.Count.Should().Be(0);
    }

    [Fact]
    public void Step_InFlight_TrailsAgainstTheWayAndLeavesWisps()
    {
        FlightClouds clouds = Flown(out float time, new Vector2(435f, 0f));

        CloudScene scene = clouds.Step(Other, true, s_soles, new Vector2(435f, 0f), time + Frame, ImpactFeelOptions.Default, plain: false);

        scene.Stretch.X.Should().BeLessThan(-0.9f);
        scene.Wisps.Count.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(WispTrail.Length);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Step_WithMotionReducedOrOnLow_LeavesNoWisps(bool reduceMotion, bool low)
    {
        ImpactFeelOptions feel = ImpactFeelOptions.Default with { ReduceMotion = reduceMotion };
        FlightClouds clouds = new();
        CloudScene scene = default;
        for (int i = 0; i < 60; i++)
        {
            scene = clouds.Step(Other, true, s_soles, new Vector2(435f, 0f), i * Frame, feel, low);
        }

        scene.Wisps.Count.Should().Be(0);
        if (reduceMotion)
        {
            (scene.Stretch, scene.Bank, scene.Dip, scene.Still).Should().Be((Vector2.Zero, 0f, 0f, true));
        }
    }

    [Fact]
    public void Draw_WithMotionReduced_HoldsStillAndFades()
    {
        ImpactFeelOptions feel = ImpactFeelOptions.Default with { ReduceMotion = true };
        FlightClouds clouds = new();
        List<VertexColor[]> drawn = [];
        for (int i = 0; i < 90; i++)
        {
            CloudScene scene = clouds.Step(Other, true, s_soles, new Vector2(435f, 0f), i * Frame, feel, plain: false);
            drawn.Add(Painted(in scene));
        }

        drawn[5].Select(v => v.Position).Should().Equal(drawn[89].Select(v => v.Position), "a still cloud fades in whole");
        drawn[5].Max(Alpha).Should().BeLessThan(drawn[89].Max(Alpha));
        drawn[45].Select(v => (v.Position, v.Color)).Should().Equal(drawn[89].Select(v => (v.Position, v.Color)));
    }

    [Fact]
    public void Draw_OnLow_TakesFewerCells()
    {
        static CloudScene Scene(bool plain)
        {
            FlightClouds clouds = new();
            CloudScene scene = default;
            for (int i = 0; i < 60; i++)
            {
                scene = clouds.Step(Other, true, s_soles, Vector2.Zero, i * Frame, ImpactFeelOptions.Default, plain);
            }

            return scene;
        }

        static float Area(bool plain)
        {
            CloudScene scene = Scene(plain);
            VertexColor[] quads = Painted(in scene);
            return quads.Chunk(4).Sum(q => (q.Max(v => v.Position.X) - q.Min(v => v.Position.X)) * (q.Max(v => v.Position.Y) - q.Min(v => v.Position.Y)));
        }

        Area(plain: true).Should().BeLessThan(Area(plain: false));
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void Draw_OnAFinerPreset_IsAsLarge(float pixel)
    {
        FlightClouds clouds = Flown(out float time, Vector2.Zero);
        CloudScene scene = clouds.Step(Other, true, s_soles, Vector2.Zero, time + Frame, ImpactFeelOptions.Default, plain: false);

        (Vector2 coarse, Vector2 fine) = (Extent(Painted(in scene)), Extent(Painted(in scene, pixel)));

        fine.X.Should().BeApproximately(coarse.X, 3f * ArtPixel);
        fine.Y.Should().BeApproximately(coarse.Y, 3f * ArtPixel);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(435f, 0f)]
    [InlineData(-435f, 0f)]
    [InlineData(0f, 435f)]
    [InlineData(0f, -435f)]
    [InlineData(307f, -307f)]
    public void Draw_InEveryDirection_LiesUnderTheSolesAndReachesThem(float x, float y)
    {
        FlightClouds clouds = Flown(out float time, new Vector2(x, y));
        CloudScene scene = clouds.Step(Other, true, s_soles, new Vector2(x, y), time + Frame, ImpactFeelOptions.Default, plain: false)
        with
        { Wisps = default };
        using HeadlessGeometry geometry = new(ArtPixel);
        FlightCloudPainter painter = new();

        painter.DrawFront(geometry.Batch, in scene);

        VertexColor[] lip = geometry.Vertices.ToArray();
        lip.Should().NotBeEmpty();
        lip.Min(v => v.Position.Y).Should().BeGreaterThanOrEqualTo(s_soles.Y - (3f * ArtPixel), "the lip covers the soles and no more");
        lip.Where(v => MathF.Abs(v.Position.X - s_soles.X) <= 4f * ArtPixel).Min(v => v.Position.Y)
            .Should().BeLessThan(s_soles.Y, "the soles sink into it");
    }

    [Fact]
    public void Draw_ACloudThatComesApart_HasNothingInFrontOfTheFigure()
    {
        FlightClouds clouds = Flown(out float time, Vector2.Zero);
        CloudScene scene = clouds.Step(Other, false, s_soles, Vector2.Zero, time + Frame, ImpactFeelOptions.Default, plain: false);
        using HeadlessGeometry geometry = new(ArtPixel);

        new FlightCloudPainter().DrawFront(geometry.Batch, in scene);

        scene.Shows.Should().BeTrue();
        geometry.VertexCount.Should().Be(0);
    }

    [Fact]
    public void Step_AtTakeOff_DipsAndRisesAndSwellsPastItsSize()
    {
        List<CloudScene> take = Take(Vector2.Zero, seconds: 2f);

        take.Max(s => s.Dip).Should().BeGreaterThan(1f, "the figure dips");
        take.Min(s => s.Dip).Should().BeLessThan(-0.3f, "and rises");
        take[^1].Dip.Should().Be(0f);

        float Width(float at)
        {
            CloudScene scene = take[(int)(at / Frame)] with { Breath = 0f, Wisps = default };
            return Extent(Lip(in scene)).X;
        }

        float swollen = Width(FlightCloudLook.SwellAfterSeconds + (FlightCloudLook.SwellSeconds / 4f));
        swollen.Should().BeGreaterThan(Width(1.9f) + ArtPixel, "the cloud swells a little too far and settles");
    }

    [Fact]
    public void Draw_AtTakeOff_SendsARingOverTheGround()
    {
        CloudScene scene = Take(Vector2.Zero, seconds: 0.15f)[^1];
        float ground = scene.Soles.Y - scene.Dip + Flight;

        Behind(in scene).Should().Contain(v => v.Position.Y > ground + 6f);
        CloudScene plain = scene with { Plain = true };
        Behind(in plain).Should().NotContain(v => v.Position.Y > ground + 6f);
    }

    [Fact]
    public void Draw_InAHover_ItsPuffsMove()
    {
        CloudScene scene = Take(Vector2.Zero, seconds: 2f)[^1];
        // A whole turn of the curls later, so that only the puffs can differ.
        CloudScene later = scene with { Breath = scene.Breath + FlightCloudLook.CurlSeconds };

        Painted(in later).Select(v => (v.Position, v.Color)).Should().NotEqual(Painted(in scene).Select(v => (v.Position, v.Color)));
    }

    [Fact]
    public void Draw_AtSprint_DrawsALongerTail()
    {
        static float Reach(float speed)
        {
            CloudScene scene = Take(new Vector2(speed, 0f), seconds: 1.5f)[^1] with { Wisps = default, Breath = 0f };
            return scene.Soles.X - Painted(in scene).Min(v => v.Position.X);
        }

        Reach(555f).Should().BeGreaterThan(Reach(435f) + (2f * ArtPixel));
    }

    [Fact]
    public void Step_OnATurn_SwingsTheTailRoundAndBanks()
    {
        FlightClouds clouds = Flown(out float time, new Vector2(435f, 0f));
        List<CloudScene> turn = [];
        for (int i = 1; i <= 90; i++)
        {
            turn.Add(clouds.Step(Other, true, s_soles, new Vector2(-435f, 0f), time + (i * Frame), ImpactFeelOptions.Default, plain: false));
        }

        turn.Max(s => MathF.Abs(s.Stretch.Y)).Should().BeGreaterThan(0.5f, "the tail goes round, not through the figure");
        turn.Max(s => MathF.Abs(s.Bank)).Should().BeGreaterThan(0.05f);
        turn[^1].Stretch.X.Should().BeApproximately(1f, 0.02f);
        turn[^1].Bank.Should().BeApproximately(0f, 0.01f);
    }

    [Fact]
    public void Step_OnAStop_LetsTheTailRunOnAndBump()
    {
        FlightClouds clouds = Flown(out float time, new Vector2(435f, 0f));
        List<float> tail = [];
        for (int i = 1; i <= 90; i++)
        {
            tail.Add(clouds.Step(Other, true, s_soles, Vector2.Zero, time + (i * Frame), ImpactFeelOptions.Default, plain: false).Stretch.X);
        }

        tail.Max().Should().BeGreaterThan(0.05f, "it runs into the cloud and past it");
        tail[^1].Should().BeApproximately(0f, 0.01f);
    }

    [Fact]
    public void Knees_GiveAtTakeOffAndLanding()
    {
        FlightClouds clouds = new();
        float time = 0f;
        float Give(bool flying, float seconds, bool reduceMotion = false)
        {
            float most = 0f;
            for (float t = 0f; t < seconds; t += Frame)
            {
                time += Frame;
                _ = clouds.Step(Other, flying, s_soles, Vector2.Zero, time, ImpactFeelOptions.Default, plain: false);
                most = MathF.Max(most, clouds.Knees(Other, time, reduceMotion));
            }

            return most;
        }

        Give(true, 0.3f, reduceMotion: true).Should().Be(0f);
        clouds.Forget(Other);
        Give(true, 0.3f).Should().BeGreaterThan(1.5f);
        _ = Give(true, 0.5f);
        Give(true, 0.5f).Should().Be(0f);
        Give(false, 0.3f).Should().BeGreaterThan(2.5f);
    }

    [Fact]
    public void Draw_AtLanding_FlattensAndBurstsIntoPuffsThatRollAway()
    {
        FlightClouds clouds = Flown(out float time, Vector2.Zero);
        Vector2 Size(float seconds)
        {
            CloudScene scene = default;
            for (float t = Frame; t <= seconds; t += Frame)
            {
                time += Frame;
                scene = clouds.Step(Other, false, s_soles, Vector2.Zero, time, ImpactFeelOptions.Default, plain: false);
            }

            return Extent(Painted(in scene));
        }

        Vector2 first = Size(2f * Frame);
        Vector2 burst = Size(0.22f);

        burst.X.Should().BeGreaterThan(first.X, "the puffs roll away");
    }

    [Fact]
    public void Draw_NeverCoversTheLegsAboveTheAnkle()
    {
        foreach (Vector2 velocity in new[] { Vector2.Zero, new Vector2(555f, 0f), new Vector2(0f, -435f) })
        {
            foreach (CloudScene scene in Take(velocity, seconds: 1.5f).Where(s => s.Shows))
            {
                CloudScene drawn = scene;
                Lip(in drawn).Should().OnlyContain(v => v.Position.Y >= drawn.Soles.Y - (3f * ArtPixel));
            }
        }
    }

    [Fact]
    public void Draw_TakesTheLightOfThePlace()
    {
        CloudScene day = Take(Vector2.Zero, seconds: 1f)[^1];
        CloudScene night = day with { Light = FlightCloudLook.LightOf(0f, 1f, 0f) };
        CloudScene dusk = day with { Light = FlightCloudLook.LightOf(18.5f, 0f, 0f) };

        (night.Light, dusk.Light).Should().Be((CloudLight.Night, CloudLight.Dusk));
        Painted(in night).Select(v => v.Color).Should().NotEqual(Painted(in day).Select(v => v.Color));
        FlightCloudLook.Shades(CloudLight.Night).Body.R.Should().BeLessThan(FlightCloudLook.Shades(CloudLight.Day).Body.R);
        FlightCloudLook.Shades(CloudLight.Dusk).Body.B.Should().BeLessThan(FlightCloudLook.Shades(CloudLight.Day).Body.B);
    }

    [Fact]
    public void Draw_TwoFlyersSideBySide_DoNotLookStamped()
    {
        CloudScene one = Take(Vector2.Zero, seconds: 1f)[^1] with { Breath = 0f };
        CloudScene two = one with { Key = one.Key + 1UL };

        Painted(in two).Select(v => v.Position).Should().NotEqual(Painted(in one).Select(v => v.Position));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pose_OfAFlyer_CapeAndTailFlutterInTheWind(bool reduceMotion)
    {
        FigureAnimator animator = new();
        CompiledVectorRig rig = HeroArt.Library.DefaultCharacterRig!;
        List<float> cape = [];
        for (int i = 0; i < 60; i++)
        {
            cape.Add(animator.Pose(new FigureMoment(Other, rig, "idle", 0f, false, new Vector2(435f, 0f), 2f + (i * Frame))
            {
                Facing = Vector2.UnitX,
                Flying = true,
                Feel = ImpactFeelOptions.Default with { ReduceMotion = reduceMotion },
            }).Layers.CapeRadians);
        }

        float swing = cape.Skip(40).Max() - cape.Skip(40).Min();
        if (reduceMotion)
        {
            swing.Should().BeLessThan(0.01f);
        }
        else
        {
            swing.Should().BeGreaterThan(FlightCloudLook.FlutterRadians);
        }
    }

    [Fact]
    public void Draw_ItsPuffsRollOverEachOther()
    {
        CloudScene scene = Take(Vector2.Zero, seconds: 2f)[^1];

        // Twelve seconds on, the breath and the curls stand as before; only the roll does not.
        CloudScene later = scene with { Breath = scene.Breath + (3f * FlightCloudLook.CurlSeconds) };

        Painted(in later).Select(v => v.Position).Should().NotEqual(Painted(in scene).Select(v => v.Position));
    }

    [Fact]
    public void Step_OnASharpTurnOrAStop_ThrowsAPuff()
    {
        static CloudScene After(Vector2 velocity, ImpactFeelOptions feel)
        {
            FlightClouds clouds = Flown(out float time, new Vector2(435f, 0f));
            return clouds.Step(Other, true, s_soles, velocity, time + Frame, feel, plain: false);
        }

        After(new Vector2(-435f, 0f), ImpactFeelOptions.Default).GustAge.Should().Be(0f);
        After(Vector2.Zero, ImpactFeelOptions.Default).GustAge.Should().Be(0f);
        After(new Vector2(307f, 307f), ImpactFeelOptions.Default).GustAge.Should().BeNegative("a gentle turn throws nothing");
        After(Vector2.Zero, ImpactFeelOptions.Default with { ReduceMotion = true }).GustAge.Should().BeNegative();

        CloudScene stopped = After(Vector2.Zero, ImpactFeelOptions.Default) with { Wisps = default, GustAge = 0.1f };
        CloudScene without = stopped with { GustAge = -1f };
        Painted(in stopped).Length.Should().BeGreaterThan(Painted(in without).Length);
    }

    [Fact]
    public void Draw_TheSideOfTheLight_HasTheBrightestRim()
    {
        CloudScene scene = Take(Vector2.Zero, seconds: 2f)[^1];
        uint glint = Packed(FlightCloudLook.Shades(CloudLight.Day).Glint);

        VertexColor[] bright = [.. Painted(in scene).Where(v => (v.Color & 0xFFFFFFu) == glint)];

        bright.Should().NotBeEmpty();
        bright.Average(v => v.Position.X).Should().BeLessThan(scene.Soles.X);
    }

    [Fact]
    public void Draw_WhileItGathers_ShowsItsBlueUndersideAtOnce()
    {
        CloudScene scene = Take(Vector2.Zero, seconds: 0.12f)[^1];
        uint rim = Packed(FlightCloudLook.Shades(CloudLight.Day).Rim);

        scene.Presence.Should().BeLessThan(FlightCloudLook.ScrapsBelow);
        Lip(in scene).Should().Contain(v => (v.Color & 0xFFFFFFu) == rim);
    }

    [Fact]
    public void TryGlow_FollowsTheCloud_ForTheMoonlightItKeeps()
    {
        FlightClouds clouds = Flown(out _, Vector2.Zero);

        clouds.TryGlow(Other, out Vector2 at, out float presence).Should().BeTrue();
        (Vector2.Distance(at, s_soles), presence).Should().Be((0f, 1f));
        clouds.TryGlow(Other + 1UL, out _, out _).Should().BeFalse();
    }

    [Fact]
    public void SeveralFlyers_AreDrawnWithoutAllocating()
    {
        const int Flyers = 6;
        FlightClouds clouds = new();
        FlightCloudPainter painter = new();
        using HeadlessGeometry geometry = new(ArtPixel);
        float time = 0f;

        AllocationResult result = AllocationProbe.Measure(200, 200, _ =>
        {
            time += Frame;
            geometry.Clear();
            for (int i = 0; i < Flyers; i++)
            {
                ulong key = (ulong)i + 1UL;
                // Each lands and takes off again in turn, so that every part of the motion is drawn while measured.
                bool flying = clouds.ReadFlight(key, Flight, time) && (time + (i * 0.3f)) % 2f < 1.4f;
                Vector2 soles = s_soles + new Vector2(i * 60f, MathF.Sin(time) * 20f);
                CloudScene scene = clouds.Step(key, flying, soles, new Vector2(time % 3f < 1.5f ? 555f : -435f, 0f), time, ImpactFeelOptions.Default, plain: false);
                painter.DrawBehind(geometry.Batch, in scene);
                painter.DrawFront(geometry.Batch, in scene);
            }

            clouds.Prune(time);
        });

        geometry.VertexCount.Should().BeGreaterThan(0);
        result.Bytes.Should().Be(0L, result.ToString());
    }

    // Every frame of a flight from its start, ending at s_soles.
    private static List<CloudScene> Take(Vector2 velocity, float seconds)
    {
        FlightClouds clouds = new();
        int frames = (int)MathF.Round(seconds / Frame) + 1;
        List<CloudScene> scenes = [];
        for (int i = 0; i < frames; i++)
        {
            Vector2 at = s_soles - (velocity * ((frames - 1 - i) * Frame));
            scenes.Add(clouds.Step(Other, true, at, velocity, i * Frame, ImpactFeelOptions.Default, plain: false));
        }

        return scenes;
    }

    private static VertexColor[] Behind(in CloudScene scene)
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        new FlightCloudPainter().DrawBehind(geometry.Batch, in scene);
        return geometry.Vertices.ToArray();
    }

    private static VertexColor[] Lip(in CloudScene scene)
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        new FlightCloudPainter().DrawFront(geometry.Batch, in scene);
        return geometry.Vertices.ToArray();
    }

    // A flyer who has flown for a second, ending at s_soles.
    private static FlightClouds Flown(out float time, Vector2 velocity)
    {
        FlightClouds clouds = new();
        for (int i = 0; i < 60; i++)
        {
            _ = clouds.Step(Other, true, s_soles - (velocity * ((59 - i) * Frame)), velocity, i * Frame, ImpactFeelOptions.Default, plain: false);
        }

        time = 59 * Frame;
        return clouds;
    }

    // The height of a jump begun at 0, as the client draws it: the server's ticks, and a straight line between them.
    private static float Arc(float seconds)
    {
        static float Tick(int tick) =>
            JumpSystem.EvaluateArcHeight(tick * ServerTick / JumpSystem.DefaultDurationSeconds, JumpSystem.DefaultPeakHeight);

        if (seconds <= 0f)
        {
            return 0f;
        }

        int before = (int)(seconds / ServerTick);
        return float.Lerp(Tick(before), Tick(before + 1), (seconds / ServerTick) - before);
    }

    private static RemoteEntityView Body(Vector2 position, Vector2 velocity, float height) =>
        new(Other, EntityKind.Player, "b", position, velocity, 7f, 40f, 40f, 0, -Vector2.UnitY, JumpHeight: height,
            Look: s_look);

    private static VertexColor[] DrawRemote(
        WorldActorRenderer actors, StillWorld world, RemoteEntityView body, float time, ImpactFeelOptions feel)
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        actors.DrawRemoteEntity(
            geometry.Batch, world.Figures(), world, in body, new ImpactPresenter(), [], new DrawMoment(feel, time));
        return geometry.Vertices.ToArray();
    }

    // The hero after a second, drawn where they stand, or lifted as high as one in flight.
    private static List<VertexColor[]> DrawOwn(Vector2 velocity, bool flying, float height, ImpactFeelOptions feel, float lifted)
    {
        StillWorld world = new();
        WorldActorRenderer actors = new(HeroArt.Library, new LootDropTracker());
        world.StandHero(world.LocalPlayerInterpolatedPosition - new Vector2(0f, lifted));
        world.Simulation.Entities.SetVelocity(world.LocalPlayer, new Velocity2D(velocity));
        world.Facing = -Vector2.UnitY;
        world.IsLocalPlayerFlying = flying;
        world.LocalPlayerJumpHeight = height;
        List<VertexColor[]> drawn = [];
        for (int i = 0; i < 90; i++)
        {
            using HeadlessGeometry geometry = new(ArtPixel);
            actors.DrawLocalEntity(
                geometry.Batch, world.Figures(), world.Own(), world.Travel, world.LocalPlayer, new ImpactPresenter(),
                new DrawMoment(feel, 1f + (i * Frame)));
            drawn.Add(geometry.Vertices.ToArray());
        }

        return drawn;
    }

    // Every frame once the cloud has gathered, so that no step of a walk passes for standing.
    private static void ShouldStandAs(List<VertexColor[]> flying, List<VertexColor[]> standing)
    {
        for (int i = 30; i < standing.Count; i++)
        {
            Holds(flying[i], standing[i]).Should().BeTrue("a flyer neither walks nor tucks, and frame {0} differs", i);
        }
    }

    // Whether the vertices of one picture stand in another, in order and in one run.
    private static bool Holds(VertexColor[] picture, VertexColor[] part)
    {
        part.Should().NotBeEmpty();
        for (int start = 0; start <= picture.Length - part.Length; start++)
        {
            int i = 0;
            while (i < part.Length && picture[start + i].Color == part[i].Color
                && Vector2.Distance(picture[start + i].Position, part[i].Position) < 0.01f)
            {
                i++;
            }

            if (i == part.Length)
            {
                return true;
            }
        }

        return false;
    }

    private static Vector2 Extent(VertexColor[] quads) => new(
        quads.Max(v => v.Position.X) - quads.Min(v => v.Position.X),
        quads.Max(v => v.Position.Y) - quads.Min(v => v.Position.Y));

    private static VertexColor[] Painted(in CloudScene scene, float pixel = ArtPixel)
    {
        using HeadlessGeometry geometry = new(pixel);
        FlightCloudPainter painter = new();
        painter.DrawBehind(geometry.Batch, in scene);
        painter.DrawFront(geometry.Batch, in scene);
        return geometry.Vertices.ToArray();
    }

    // A colour as a vertex holds it, without its opacity.
    private static uint Packed(ColorRgba colour) => (uint)(colour.R | (colour.G << 8) | (colour.B << 16));

    private static uint Alpha(VertexColor vertex) => vertex.Color >> 24;
}
