// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.Overlays.LootAndFishing;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Rendering.World.Fishing.Painters;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 217, after its review: what the own character shows of a rod and a boat, through the presenters.</summary>
public sealed class BoatAndRodReviewTests
{
    private const float ArtPixel = 1.5f;
    private const float Tile = 32f;
    private const uint Rod = 372U;
    private const uint Sailboat = 404U;

    private static readonly Vector2 s_land = new(40.5f * 32f, 40.5f * 32f);

    [Fact]
    public void ALineOut_LetsNobodyRest_InThePicture()
    {
        VertexColor[] standing = Figure(RestMode.None);

        Figure(RestMode.Sitting).Should().Equal(standing, "sitting with a line out still holds the rod");
    }

    [Fact]
    public void SteppingOffInWater_WadesAtOnce_WhenTheHullHasGone()
    {
        StillWorld afloat = Harbour(out Vector2 water);
        StillWorld fresh = Harbour(out _);
        WorldActorRenderer own = new(HeroArt.Library, new LootDropTracker());
        WorldActorRenderer wader = new(HeroArt.Library, new LootDropTracker());
        afloat.StandHero(water);
        fresh.StandHero(water);
        afloat.Hold(Sailboat);
        _ = Draw(own, afloat, 10f);
        _ = Draw(own, afloat, 10.1f);
        afloat.Hold(0U);
        _ = Draw(own, afloat, 10.2f);

        // Past the 0.22 s of the hull, while the ring on the water still spreads.
        float left = Top(Draw(own, afloat, 10.2f + 0.3f));
        float stood = Top(Draw(wader, fresh, 10.2f + 0.3f));

        left.Should().BeApproximately(stood, 1.6f, "the figure is in the water, not on it");
    }

    [Fact]
    public void ThePlateOfAFlyingSailor_HangsWhereAFlyersDoes()
    {
        StillWorld world = Harbour(out Vector2 water);
        world.StandHero(water);
        world.IsLocalPlayerFlying = true;
        float emptyHanded = OwnPlate(world);

        world.Hold(Sailboat);

        OwnPlate(world).Should().Be(emptyHanded, "a flyer is not aboard");
    }

    [Fact]
    public void ThePlateOfASailorSideOn_StandsAftOfTheSail()
    {
        StillWorld world = Harbour(out Vector2 water);
        world.StandHero(water);
        world.Hold(Sailboat);

        NameplatePlate plate = OwnPlateOf(world, out CameraRig2D camera);

        float width = MathF.Max(plate.NameRowWidth, plate.Title!.RealmWidth) + (NameplatePlate.QuadPad * 2f);
        Vector2 sail = water + new Vector2(-13f, 0f); // where the sail of a boat heading east begins
        (plate.CentreX + (width * 0.5f)).Should().BeLessThanOrEqualTo(camera.Camera.WorldToScreen(in sail).X + 1f);
    }

    [Fact]
    public void TheLandingRing_IsCountedFromTheLanding()
    {
        Vector2 water = new(320f, 320f);
        CastStage stage = new(water - new Vector2(0f, 64f), water);
        CastScene landed = stage.After(FishingPhase.Waiting, CastStory.LandsAfter(still: false) + 0.05f);

        using HeadlessGeometry geometry = new(ArtPixel);
        Vector2 at = landed.Water;
        FishingPresenter.Draw(geometry.Batch, HeroArt.Library, in landed, at - new Vector2(0f, 60f), at - new Vector2(0f, 64f), ItemRarity.Common);

        float reach = 0f;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            if (MathF.Abs(vertex.Position.Y - at.Y) < 14f)
            {
                reach = MathF.Max(reach, MathF.Abs(vertex.Position.X - at.X));
            }
        }

        reach.Should().BeInRange(5f, 9f, "the ring of a float that just landed is small");
    }

    [Theory]
    [InlineData(0f, 16f)]
    [InlineData(4f, 32f)]
    public void TheMarkOfABite_IsNeverOverTheFigure(float aside, float below)
    {
        Vector2 fisher = new(320f, 320f);
        using HeadlessGeometry geometry = new(ArtPixel);

        FishingBitePainter.Draw(geometry.Batch, fisher + new Vector2(aside, below), fisher, 0.1f, still: false);

        geometry.VertexCount.Should().BeGreaterThan(0);
        foreach (VertexColor vertex in geometry.Vertices)
        {
            bool over = MathF.Abs(vertex.Position.X - fisher.X) < FisherFigure.HalfWidth &&
                vertex.Position.Y > fisher.Y - FisherFigure.HeadTop && vertex.Position.Y < fisher.Y + FisherFigure.Below;
            over.Should().BeFalse($"the mark at {vertex.Position} would cover the fisher");
        }
    }

    [Theory]
    [InlineData(ToolCapabilities.Fishing, true)]
    [InlineData(ToolCapabilities.None, false)]
    public void ARod_IsWhatCanFish_HoweverItIsCarried(ToolCapabilities capabilities, bool rod)
    {
        StillWorld world = new();
        world.Items.Rules.Items.TryGet(Rod, out ItemArchetype? shipped).Should().BeTrue();

        CastDirector.HoldsRod(shipped! with { Capabilities = capabilities }, downed: false, riding: false, aboard: false).Should().Be(rod);
    }

    [Fact]
    public void AWalkAfterACastIsCalledOff_IsDrawnAsAnyWalk()
    {
        StillWorld fished = new();
        StillWorld plain = new();
        WorldActorRenderer angler = new(HeroArt.Library, new LootDropTracker());
        WorldActorRenderer walker = new(HeroArt.Library, new LootDropTracker());
        foreach ((StillWorld world, WorldActorRenderer renderer) in new[] { (fished, angler), (plain, walker) })
        {
            world.StandHero(s_land);
            world.Hold(Rod);
            _ = Draw(renderer, world, 10f);
        }

        fished.LocalFishing = new FishingView(FishingPhase.Waiting, 43, 40);
        _ = Draw(angler, fished, 10.1f);
        _ = Draw(walker, plain, 10.1f);
        _ = Draw(angler, fished, 12f);
        _ = Draw(walker, plain, 12f);
        fished.LocalFishing = new FishingView(FishingPhase.Cancelled, 43, 40);
        fished.Simulation.Entities.SetVelocity(fished.LocalPlayer, new Velocity2D(-90f, 0f));
        plain.Simulation.Entities.SetVelocity(plain.LocalPlayer, new Velocity2D(-90f, 0f));
        fished.Facing = plain.Facing = -Vector2.UnitX;

        _ = Draw(angler, fished, 12.1f);
        _ = Draw(walker, plain, 12.1f);
        // Past the blend from one clip into the other, while the end still plays.
        VertexColor[] after = Draw(angler, fished, 12.6f);
        VertexColor[] walk = Draw(walker, plain, 12.6f);

        after.Length.Should().BeGreaterThan(walk.Length, "the line and the float still play out");
        after.Take(walk.Length).Should().Equal(walk, "the body and the rod are the walk's");
    }

    [Fact]
    public void AHeldCatch_RisesWithAJump()
    {
        float grounded = HeldAt(jump: 0f);

        HeldAt(jump: 14f).Should().BeApproximately(grounded - 14f, 0.1f);
    }

    [Fact]
    public void AHeldCatch_IsKeptClear()
    {
        StillWorld world = new();
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(s_land);
        using Carbon.Graphics.Fonts.Rendering.BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(Carbon.Desktop.Abstractions.Localization.GameText.Current.Locales[0]), 1f);
        CatchPlateRenderer plate = new();
        CatchCard card = new(374U, s_land - new Vector2(0f, 57f), 1f);

        RectangleF kept = plate.Layout(card, world, camera, font, OverlayScale.One, reduceMotion: true);

        kept.Width.Should().BePositive();
        kept.Bottom.Should().BeGreaterThan(card.Anchor.Y, "the fish under the plate is kept clear too");
        plate.Layout(null, world, camera, font, OverlayScale.One, reduceMotion: true).Should().Be(default(RectangleF));
    }

    // The own figure with a line out, drawn after the rest it was told to take.
    private static VertexColor[] Figure(RestMode rest)
    {
        StillWorld world = new();
        WorldActorRenderer renderer = new(HeroArt.Library, new LootDropTracker());
        world.StandHero(s_land);
        world.Hold(Rod);
        world.RestMode = rest;
        _ = Draw(renderer, world, 10f);
        world.LocalFishing = new FishingView(FishingPhase.Waiting, 43, 40);
        _ = Draw(renderer, world, 10.1f);
        return Draw(renderer, world, 12f);
    }

    private static float HeldAt(float jump)
    {
        StillWorld world = new();
        WorldActorRenderer renderer = new(HeroArt.Library, new LootDropTracker());
        world.StandHero(s_land);
        world.Hold(Rod);
        world.LocalPlayerJumpHeight = jump;
        _ = Draw(renderer, world, 10f);
        world.LocalFishing = new FishingView(FishingPhase.Waiting, 43, 40);
        _ = Draw(renderer, world, 10.1f);
        world.LocalFishing = new FishingView(FishingPhase.Caught, 43, 40, 374U);
        _ = Draw(renderer, world, 15f);
        _ = Draw(renderer, world, 16f);
        return renderer.LocalCatch!.Value.Anchor.Y;
    }

    private static VertexColor[] Draw(WorldActorRenderer renderer, StillWorld world, float time)
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        renderer.DrawLocalEntity(
            geometry.Batch, world.Figures(), world.Own(), world.Travel, world.LocalPlayer, new ImpactPresenter(), new DrawMoment(ImpactFeelOptions.Default, time));
        return geometry.Vertices.ToArray();
    }

    // A still world with a pool of shallow water away from its house.
    private static StillWorld Harbour(out Vector2 water)
    {
        StillWorld world = new();
        for (int y = 36; y <= 44; y++)
        {
            for (int x = 36; x <= 44; x++)
            {
                world.ChunkWorld.LayTile(x, y, new MapTile(BiomeKind.ShallowWater, WaterDepth.ToElevation(0.03f), 0.5f, 0.5f, false, 0));
            }
        }

        water = new Vector2(40.5f * Tile, 40.5f * Tile);
        return world;
    }

    private static float Top(VertexColor[] vertices) => vertices.Min(static vertex => vertex.Position.Y);

    private static float OwnPlate(StillWorld world) => OwnPlateOf(world, out _).Bottom;

    private static NameplatePlate OwnPlateOf(StillWorld world, out CameraRig2D camera)
    {
        world.Entities.Clear(); // at rest: in a fight the hero has no plate
        CombatFeedbackTracker feedback = new();
        camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(world.LocalPlayerInterpolatedPosition);
        using Carbon.Graphics.Fonts.Rendering.BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(Carbon.Desktop.Abstractions.Localization.GameText.Current.Locales[0]), 1f);
        using GameFontSet fonts = new(font);
        OverlayLayout layout = new(new LootLabelLayout(new LootDropTracker()));
        for (int frame = 1; frame <= 3; frame++)
        {
            layout.Layout(
                TestOverlay.Frame(feedback, camera, fonts, frame * 0.1f) with { Art = HeroArt.Library, RealmTitles = true },
                world.Figures(), world.Own(), world.Roll());
        }

        return layout.Plates.ToArray().Single(static plate => plate.Id == ulong.MaxValue);
    }
}
