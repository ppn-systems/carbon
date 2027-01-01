// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Status.Targeting;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.Overlays;
using Carbon.App.Rendering.Overlays.LootAndFishing;
using Carbon.App.Rendering.Overlays.Nameplates;
using Carbon.App.Rendering.Overlays.Plates;
using Carbon.App.Rendering.World.Loot;
using Carbon.App.Ui.Fonts;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Nothing stands on the hero (prompt 277): plates keep clear of their head and hand, a name over loot stands over its
/// icon, two numbers do not share a place, the prompt covers neither the thing nor the hero, and what is drawn over the
/// hero lets them show through.
/// </summary>
public sealed class NothingOnTheHeroTests
{
    private const float Frame = 1f / 60f;

    [Fact]
    public void No_plate_covers_the_head_of_the_hero()
    {
        StillWorld world = new();
        Vector2 hero = new(40f * 32f, 40f * 32f);
        world.StandHero(hero);
        world.Entities.Clear();
        world.Entities.Add(Monster(1UL, hero + new Vector2(2f, 4f)));
        world.Entities.Add(Monster(2UL, hero + new Vector2(-14f, 2f)));

        OverlayLayout layout = LayOut(world, out CameraRig2D camera, frames: 40);

        RectangleF box = HeroOutline.LocalBox(world.Figures(), world.Own(), HeroArt.Library);
        Vector2 top = camera.Camera.WorldToScreen(new Vector2(box.X, box.Y));
        Vector2 chest = camera.Camera.WorldToScreen(new Vector2(box.X + box.Width, box.Y + (box.Height * 0.66f)));
        RectangleF head = new(top.X, top.Y, chest.X - top.X, chest.Y - top.Y);
        NameplatePlate[] shown = [.. layout.Plates.ToArray().Where(static p => p.Alpha > 0f && p.BarWidth > 0f)];
        shown.Should().NotBeEmpty();
        foreach (NameplatePlate plate in shown)
        {
            RectangleF bar = new(plate.CentreX - (plate.BarWidth * 0.5f), plate.Bottom - plate.BarHeight, plate.BarWidth, plate.BarHeight);
            bar.Overlaps(in head).Should().BeFalse($"the plate of {plate.Id} covers the head of the hero");
        }
    }

    [Theory]
    [InlineData(false, 7f)] // a slime
    [InlineData(true, 7f)] // the hero
    [InlineData(false, 26f)] // a boss
    public void A_number_starts_beside_the_head_of_whoever_was_hit(bool hero, float radius)
    {
        StillWorld world = new();
        Vector2 at = new(40f * 32f, 40f * 32f);
        world.StandHero(at);
        world.Entities.Clear();
        Vector2 foe = at + new Vector2(120f, 0f);
        world.Entities.Add(Monster(7UL, foe) with { Radius = radius });
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(at);
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 1f);
        using GameFontSet fonts = new(font);
        CombatFeedbackTracker tracker = new();
        CombatFeedbackEvent blow = hero
            ? new CombatFeedbackEvent(at, 7f, false, false, IsLocalVictim: true)
            : new CombatFeedbackEvent(foe, 7f, false, false, TargetNetworkId: 7UL);
        tracker.Texts.Add(in blow, ColorRgba.White);
        NumberStarts.Place(TestOverlay.Frame(tracker, camera, fonts) with { Art = HeroArt.Library }, names: null, world.Figures(), world.Own());

        RectangleF number = CombatTextRenderer.BoxOf(
            in tracker.Texts.FromOldest(CombatTextFeed.Capacity - 1), font, camera, OverlayScale.One, reduceMotion: true);

        RectangleF figure = hero
            ? HeroOutline.LocalBox(world.Figures(), world.Own(), HeroArt.Library)
            : new RectangleF(
                foe.X - FigureBox.HalfWidth, foe.Y + radius - FigureCrown.Height(world.Entities[0], HeroArt.Library, world.Figures()),
                FigureBox.HalfWidth * 2f, FigureCrown.Height(world.Entities[0], HeroArt.Library, world.Figures()));
        Vector2 min = camera.Camera.WorldToScreen(new Vector2(figure.X, figure.Y));
        Vector2 max = camera.Camera.WorldToScreen(new Vector2(figure.X + figure.Width, figure.Y + figure.Height));
        (number.X >= max.X - 1f || number.X + number.Width <= min.X + 1f).Should().BeTrue($"{number} beside {min}..{max}");
        (number.Y + (number.Height * 0.5f)).Should().BeInRange(min.Y, max.Y - ((max.Y - min.Y) * 0.4f), "at the head");
    }

    [Fact]
    public void The_heros_name_leaves_in_a_fight_and_comes_back()
    {
        StillWorld world = new();
        Vector2 hero = new(40f * 32f, 40f * 32f);
        world.StandHero(hero);
        world.Entities.Clear();
        world.Entities.Add(Monster(7UL, hero + new Vector2(120f, 0f)));
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 1f);
        using GameFontSet fonts = new(font);
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(hero);
        CombatFeedbackTracker feedback = new();
        OverlayLayout layout = new(new LootLabelLayout(new LootDropTracker()));
        float time = 0f;
        float Alpha(float seconds)
        {
            for (float passed = 0f; passed < seconds; passed += 0.1f)
            {
                time += 0.1f;
                feedback.Update(world, world, world.Events, 0.1f, time, null);
                layout.Layout(TestOverlay.Frame(feedback, camera, fonts, time) with { Art = HeroArt.Library, RealmTitles = true }, world.Figures(), world.Own(), world.Roll());
            }

            return layout.Plates.ToArray().Where(static p => p.Id == ulong.MaxValue).Select(static p => p.Alpha).FirstOrDefault();
        }

        Alpha(1f).Should().Be(1f, "at rest the hero has their name");
        world.Combat(new CombatFeedbackEvent(hero, 4f, false, false, TargetNetworkId: 7UL, AttackerNetworkId: 9UL));
        Alpha(0.5f).Should().Be(1f, "somebody else's blow is not the hero's fight");
        world.Combat(new CombatFeedbackEvent(hero, 4f, false, false, TargetNetworkId: 7UL, IsLocalAttacker: true));
        Alpha(0.5f).Should().Be(0f, "a blow was given to a monster");
        layout.HeroPlateBox.Width.Should().Be(0f, "a plate that is gone takes no room");
        Alpha(5f).Should().Be(0f, "six seconds have not passed");
        Alpha(1f).Should().Be(1f, "the fight is over");
        world.Combat(new CombatFeedbackEvent(hero, 4f, false, false, IsLocalVictim: true, AttackerNetworkId: 7UL));
        Alpha(0.5f).Should().Be(0f, "a monster struck the hero");
        feedback.Forget();
        Alpha(0.5f).Should().Be(1f, "a fight stays with the world it was fought in");
    }

    [Theory]
    [InlineData(1.95f)]
    [InlineData(1.55f)]
    public void The_heros_and_the_targets_names_keep_their_own_place_at_ui_scale_two(float zoom)
    {
        StillWorld world = new();
        Vector2 hero = new(40f * 32f, 40f * 32f);
        world.StandHero(hero);
        world.Entities.Clear();
        Vector2 foe = hero + new Vector2(160f, 0f);
        world.Entities.Add(Monster(7UL, foe));
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 2f);
        using GameFontSet fonts = new(font);
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(hero);
        camera.Camera.Zoom = zoom;
        CombatFeedbackTracker feedback = new();
        feedback.Update(world, world, world.Events, 0.1f, 0f, foe);
        OverlayLayout layout = new(new LootLabelLayout(new LootDropTracker()));
        OverlayFrame frame = TestOverlay.Frame(feedback, camera, fonts) with
        {
            Art = HeroArt.Library,
            RealmTitles = true,
            Scale = new OverlayScale(2f),
        };

        layout.Layout(in frame, world.Figures(), world.Own(), world.Roll());

        float heroX = camera.Camera.WorldToScreen(hero).X;
        float foeX = camera.Camera.WorldToScreen(foe).X;
        RectangleF own = layout.HeroPlateBox;
        RectangleF target = layout.Names.PlateBoxOf(7UL);
        (own.X + (own.Width * 0.5f)).Should().BeApproximately(heroX, 1.5f, $"the hero's name {own} is over their head");
        (target.X + (target.Width * 0.5f)).Should().BeApproximately(foeX, 1.5f, $"the target's name {target} is over its head");
        RectangleF body = frame.OnScreen(HeroOutline.LocalBox(world.Figures(), world.Own(), HeroArt.Library));
        (own.Y + own.Height).Should().BeInRange(body.Y - 10f, body.Y - 8f, $"the hero's name {own} sits just over {body}");
        RectangleF head = layout.Names.TargetHead;
        (target.Y + target.Height).Should().BeInRange(head.Y - 10f, head.Y - 8f, $"the target's name {target} sits just over {head}");
    }

    [Fact]
    public void A_name_that_is_let_go_fades_with_what_it_said()
    {
        StillWorld world = new();
        Vector2 hero = new(40f * 32f, 40f * 32f);
        world.StandHero(hero);
        world.Entities.Clear();
        Vector2 foe = hero + new Vector2(120f, 0f);
        world.Entities.Add(Monster(7UL, foe) with { CurrentHealth = 10f });
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 1f);
        using GameFontSet fonts = new(font);
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(hero);
        CombatFeedbackTracker feedback = new();
        OverlayLayout layout = new(new LootLabelLayout(new LootDropTracker()));
        float time = 0f;
        void Frame(Vector2? pointer, float seconds)
        {
            time += seconds;
            feedback.Update(world, world, world.Events, seconds, time, pointer);
            layout.Layout(TestOverlay.Frame(feedback, camera, fonts, time) with { Art = HeroArt.Library }, world.Figures(), world.Own(), world.Roll());
        }

        for (int i = 0; i < 4; i++)
        {
            Frame(foe, 0.1f);
        }

        // The engaged target is held a while after the pointer leaves it.
        for (int i = 0; i < 70; i++)
        {
            Frame(null, 0.1f);
            if (layout.Plates.ToArray().Any(static p => p.Id == 7UL && p.Alpha < 1f))
            {
                break;
            }
        }

        NameplatePlate fading = layout.Plates.ToArray().Single(static p => p.Id == 7UL);
        fading.Alpha.Should().BeInRange(0.01f, 0.99f);
        fading.Shows.Name.Should().BeTrue();
        fading.BarWidth.Should().BeGreaterThan(0f);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void A_critical_number_stands_over_the_plate_not_across_it(float zoom)
    {
        StillWorld world = new();
        Vector2 hero = new(40f * 32f, 40f * 32f);
        world.StandHero(hero);
        world.Entities.Clear();
        Vector2 foe = hero + new Vector2(120f, 0f);
        world.Entities.Add(Monster(7UL, foe));
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 1f);
        using GameFontSet fonts = new(font);
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(hero);
        camera.Camera.Zoom = zoom;
        CombatFeedbackTracker feedback = new();
        feedback.Update(world, world, world.Events, 0.1f, 0f, foe);
        OverlayLayout layout = new(new LootLabelLayout(new LootDropTracker()));
        OverlayFrame frame = TestOverlay.Frame(feedback, camera, fonts) with { Art = HeroArt.Library };
        layout.Layout(in frame, world.Figures(), world.Own(), world.Roll());
        CombatFeedbackEvent blow = new(foe, 41f, IsCritical: true, IsHeal: false, TargetNetworkId: 7UL);
        feedback.Texts.Add(in blow, ColorRgba.White);
        NumberStarts.Place(in frame, layout.Names, world.Figures(), world.Own());
        RectangleF plate = layout.Names.PlateBoxOf(7UL);

        for (int step = 0; step < 4; step++)
        {
            RectangleF number = CombatTextRenderer.BoxOf(
                in feedback.Texts.FromOldest(CombatTextFeed.Capacity - 1), font, camera, OverlayScale.One, reduceMotion: false);
            number.Overlaps(in plate).Should().BeFalse($"step {step}: {number} on {plate}");
            feedback.Texts.Update(0.05f);
        }
    }

    [Fact]
    public void The_plate_of_the_target_is_placed_first()
    {
        NameplatePlacement placement = new();
        RectangleF own = new(0f, 100f, 50f, 20f);
        int near = placement.Add(in own, 130f, PlatePriority.Near, 1f, PlateSeat.None);
        int target = placement.Add(in own, 130f, PlatePriority.Target, 9000f, PlateSeat.None, mustShow: true);

        OverlayReserve reserve = default;
        placement.Solve(in reserve, Frame);

        placement.RectOf(target).Should().Be(own, "the far target takes its own place before a near plate");
        placement.RectOf(near).Y.Should().Be(76f);
    }

    [Fact]
    public void A_plate_with_no_free_place_is_shown_only_for_the_target_and_the_hero()
    {
        NameplatePlacement placement = new();
        RectangleF own = new(0f, 100f, 50f, 20f);
        int other = placement.Add(in own, 130f, PlatePriority.Near, 1f, PlateSeat.None);
        int hero = placement.Add(in own, 130f, PlatePriority.Near, 0f, PlateSeat.None, mustShow: true);
        OverlayReserve reserve = default;
        reserve.Add(new RectangleF(-100f, 0f, 300f, 300f));

        placement.Solve(in reserve, Frame);

        placement.IsShown(other).Should().BeFalse();
        placement.IsShown(hero).Should().BeTrue();
        placement.RectOf(hero).Y.Should().Be(134f, "it takes the last place");
    }

    [Fact]
    public void A_plate_stays_until_a_better_place_was_free_for_400_ms()
    {
        PlateSeat seat = PlateSeat.None.Next(PlatePlace.Up, keptFree: false, Frame);
        seat.Place.Should().Be(PlatePlace.Up, "a new plate takes the first free place");

        seat = seat.Next(PlatePlace.Own, keptFree: true, 0.39f);
        seat.Place.Should().Be(PlatePlace.Up);
        seat = seat.Next(PlatePlace.Up, keptFree: true, Frame);
        seat.BetterFor.Should().Be(0f, "the better place was taken again, so the wait starts over");
        seat = seat.Next(PlatePlace.Own, keptFree: true, 0.39f);
        seat.Place.Should().Be(PlatePlace.Up);
        seat.Next(PlatePlace.Own, keptFree: true, 0.02f).Place.Should().Be(PlatePlace.Own);
        seat.Next(PlatePlace.Left, keptFree: false, Frame).Place.Should().Be(PlatePlace.Left, "a place that was taken is left at once");
    }

    [Fact]
    public void A_plate_glides_to_its_new_place_in_120_ms_and_jumps_with_reduced_motion()
    {
        PlateGlide.At(Vector2.Zero, new Vector2(0f, -20f), 0.06f, reduceMotion: false).Y.Should().BeInRange(-19f, -11f);
        PlateGlide.At(Vector2.Zero, new Vector2(0f, -20f), 0.12f, reduceMotion: false).Should().Be(new Vector2(0f, -20f));
        PlateGlide.At(Vector2.Zero, new Vector2(0f, -20f), 0f, reduceMotion: true).Should().Be(new Vector2(0f, -20f));
    }

    [Theory]
    [InlineData(0f, -1f)]
    [InlineData(0f, 1f)]
    [InlineData(1f, 0f)]
    [InlineData(-1f, 0f)]
    public void A_plate_stands_clear_of_the_sail_in_every_view(float faceX, float faceY)
    {
        StillWorld world = new();
        for (int y = 36; y <= 44; y++)
        {
            for (int x = 36; x <= 44; x++)
            {
                world.ChunkWorld.LayTile(x, y, new MapTile(
                    BiomeKind.ShallowWater, WaterDepth.ToElevation(0.03f), 0.5f, 0.5f, false, 0));
            }
        }

        Vector2 water = new(40.5f * 32f, 40.5f * 32f);
        world.StandHero(water);
        world.Entities.Clear();
        world.Hold(404);
        world.Facing = new Vector2(faceX, faceY);

        OverlayLayout layout = LayOut(world, out CameraRig2D camera, frames: 3);

        _ = HeroArt.Library.TryGetRide(404, out CompiledRideArt? boat);
        RectangleF sail = SailOutline.World(boat!, water, DirectionExtensions.FromVector(world.Pose.Facing, Direction8.South));
        sail.Width.Should().BeGreaterThan(0f);
        float left = camera.Camera.WorldToScreen(new Vector2(sail.X, sail.Y)).X;
        float right = camera.Camera.WorldToScreen(new Vector2(sail.X + sail.Width, sail.Y)).X;
        NameplatePlate plate = layout.Plates.ToArray().Single(static p => p.Id == ulong.MaxValue);
        float half = MathF.Max(plate.NameRowWidth, plate.Title!.RealmWidth) * 0.5f;
        (plate.CentreX + half <= left || plate.CentreX - half >= right).Should().BeTrue("the plate touches the sail");
    }

    [Fact]
    public void A_wait_starts_again_when_another_place_is_the_better_one()
    {
        PlateSeat seat = new(PlatePlace.Below, 0f);
        seat = seat.Next(PlatePlace.Left, keptFree: true, 0.3f);
        seat = seat.Next(PlatePlace.Own, keptFree: true, 0.3f);

        seat.Place.Should().Be(PlatePlace.Below, "neither place was free for 400 ms");
        seat.Next(PlatePlace.Own, keptFree: true, 0.15f).Place.Should().Be(PlatePlace.Own);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_prompt_over_a_thing_clears_the_text_that_stands_over_it(bool drop)
    {
        StillWorld world = new();
        Vector2 hero = new(40f * 32f, 40f * 32f);
        world.StandHero(hero);
        world.Entities.Clear();
        Vector2 at = hero + new Vector2(0f, -40f); // north of the hero: under the thing is where they stand
        world.Add(6UL, drop ? EntityKind.LootDrop : EntityKind.Monster, "Loot", at, 2, loot: drop ? 3 : 0);
        if (!drop)
        {
            world.Entities.Clear();
            world.Entities.Add(Monster(6UL, at));
        }

        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 1f);
        OverlayLayout layout = LayOut(world, out CameraRig2D camera, frames: 40);
        using GameFontSet fonts = new(font);
        OverlayLayout labels = new(new LootLabelLayout(new LootDropTracker()));
        labels.Layout(TestOverlay.Frame(new CombatFeedbackTracker(), camera, fonts) with { Art = HeroArt.Library }, world.Figures(), world.Own(), world.Roll());
        RectangleF text = drop ? labels.TextBoxOf(6UL) : layout.TextBoxOf(6UL);
        text.Width.Should().BeGreaterThan(0f);
        float textTop = text.Y;
        Vector2 screen = camera.Camera.WorldToScreen(in at);
        RectangleF thing = new(screen.X - 20f, textTop, 40f, screen.Y + 10f - textTop);
        Vector2 feet = camera.Camera.WorldToScreen(in hero);
        InteractionPrompt prompt = new(InteractionKind.PickUp, thing, new RectangleF(feet.X - 22f, screen.Y + 12f, 44f, 72f));

        RectangleF placed = prompt.Place(70f, 22f);

        (placed.Y + placed.Height).Should().BeLessThanOrEqualTo(textTop, "it stands over the text, not on it");
    }

    [Theory]
    [InlineData(0.75f)]
    [InlineData(1f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    public void A_prompt_clears_the_heros_name_at_every_ui_scale(float ui)
    {
        using UiScaleState scale = new(() => ui) { Choice = ui };
        scale.Resize((int)(1280 * ui), (int)(720 * ui));
        RectangleF At(float x, float y, float width, float height) => new(x * ui, y * ui, width * ui, height * ui);
        InteractionPrompt window = new(InteractionKind.PickUp, At(620f, 330f, 40f, 40f), At(612f, 290f, 56f, 80f))
        {
            HeroPlate = At(593f, 250f, 93f, 34f),
            ThingText = At(600f, 376f, 80f, 18f),
        };

        InteractionPrompt canvas = window.OnCanvas(scale);
        RectangleF placed = canvas.Place(70f, 22f);

        placed.Overlaps(canvas.HeroPlate).Should().BeFalse($"{placed} on the hero's name {canvas.HeroPlate}");
        placed.Overlaps(canvas.Hero).Should().BeFalse();
        placed.Overlaps(canvas.ThingText).Should().BeFalse("the thing's name went below it");
    }

    [Fact]
    public void A_prompt_goes_under_the_name_that_went_below_its_thing()
    {
        InteractionPrompt prompt = new(InteractionKind.PickUp, new RectangleF(620f, 380f, 40f, 40f), new RectangleF(612f, 290f, 56f, 80f))
        {
            ThingText = new RectangleF(590f, 424f, 100f, 70f),
        };

        RectangleF placed = prompt.Place(70f, 22f);

        placed.Y.Should().Be(494f);
    }

    [Fact]
    public void A_prompt_that_goes_over_its_thing_stays_off_the_heros_name()
    {
        RectangleF hero = new(612f, 290f, 56f, 80f);
        RectangleF plate = new(593f, 250f, 93f, 34f);
        InteractionPrompt prompt = new(InteractionKind.PickUp, new RectangleF(560f, 297f, 45f, 60f), hero) { HeroPlate = plate };

        RectangleF placed = prompt.Place(70f, 22f);

        placed.Overlaps(in plate).Should().BeFalse($"{placed}");
        placed.Overlaps(in hero).Should().BeFalse($"{placed}");
    }

    [Fact]
    public void A_hat_lifts_the_plate()
    {
        _ = CharacterLookResolver.TryResolve(HeroArt.Library, new StillWorld().Races.Current, default, out CompiledVectorRig? rig, out _);
        const ushort Helm = 17;

        float bare = HeroOutline.Height(HeroArt.Library, rig, 0);
        float hatted = HeroOutline.Height(HeroArt.Library, rig, Helm);

        bare.Should().Be(rig!.WorldHeight);
        hatted.Should().BeGreaterThan(bare + 3f);
    }

    [Fact]
    public void Two_ticks_on_the_hero_share_neither_a_place_nor_their_face()
    {
        StillWorld world = new();
        Vector2 hero = new(40f * 32f, 40f * 32f);
        world.StandHero(hero);
        CombatFeedbackEvent poison = new(hero, 7f, false, false, StatusEffectId: 1, IsLocalVictim: true, StatusEffectLevel: 2);
        CombatFeedbackEvent bleed = poison with { Amount = 3f, StatusEffectId = 2, StatusEffectLevel = 3 };
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(hero);
        RectangleF body = HeroOutline.LocalBox(world.Figures(), world.Own(), HeroArt.Library);
        Vector2 top = camera.Camera.WorldToScreen(new Vector2(body.X, body.Y));
        Vector2 chest = camera.Camera.WorldToScreen(new Vector2(body.X + body.Width, body.Y + (body.Height * 0.66f)));
        RectangleF head = new(top.X, top.Y, chest.X - top.X, chest.Y - top.Y);
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 1f);
        using GameFontSet fonts = new(font);
        CombatFeedbackTracker tracker = new();
        tracker.Texts.Add(in poison, ColorRgba.White);
        tracker.Texts.Update(0.05f);
        tracker.Texts.Add(in bleed, ColorRgba.White);
        CombatTextFeed feed = tracker.Texts;
        NumberStarts.Place(TestOverlay.Frame(tracker, camera, fonts) with { Art = HeroArt.Library }, names: null, world.Figures(), world.Own());

        for (int step = 0; step < 8; step++)
        {
            RectangleF first = CombatTextRenderer.BoxOf(in feed.FromOldest(CombatTextFeed.Capacity - 2), font, camera, OverlayScale.One, reduceMotion: false);
            RectangleF second = CombatTextRenderer.BoxOf(in feed.FromOldest(CombatTextFeed.Capacity - 1), font, camera, OverlayScale.One, reduceMotion: false);
            first.Overlaps(in second).Should().BeFalse($"step {step}: {first} and {second}");
            first.Overlaps(in head).Should().BeFalse($"step {step}: {first} covers the face");
            second.Overlaps(in head).Should().BeFalse($"step {step}: {second} covers the face");
            feed.Update(0.1f);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hits_on_one_monster_stand_a_line_apart(bool critical)
    {
        CombatTextFeed feed = new();
        CombatFeedbackEvent hit = new(Vector2.Zero, 12f, false, false, TargetNetworkId: 7UL);
        feed.Add(in hit, ColorRgba.White);
        feed.Update(0.15f);
        CombatFeedbackEvent next = hit with { IsCritical = critical };
        feed.Add(in next, ColorRgba.White);
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 1f);

        for (float age = 0.15f; age < 0.7f; age += 0.1f)
        {
            feed.Update(0.1f);
            RectangleF first = CombatTextRenderer.BoxOf(in feed.FromOldest(CombatTextFeed.Capacity - 2), font, camera, OverlayScale.One, reduceMotion: false);
            RectangleF second = CombatTextRenderer.BoxOf(in feed.FromOldest(CombatTextFeed.Capacity - 1), font, camera, OverlayScale.One, reduceMotion: false);
            first.Overlaps(in second).Should().BeFalse($"age {age}: {first} and {second}");
        }
    }

    [Fact]
    public void A_number_that_starts_later_takes_the_first_place_again()
    {
        CombatTextFeed feed = new();
        CombatFeedbackEvent hit = new(Vector2.Zero, 7f, false, false, TargetNetworkId: 5UL);

        feed.Add(in hit, ColorRgba.White);
        feed.Update(0.3f);
        feed.Add(in hit, ColorRgba.White);

        feed.FromOldest(CombatTextFeed.Capacity - 1).Lift.Should().Be(0f);
    }

    [Fact]
    public void A_loot_name_has_the_colour_of_its_rarity_and_starts_above_the_icon()
    {
        LootLabelStack stack = new();
        stack.Add(0, new Vector2(100f, 100f), new Vector2(200f, 300f), 60f, (int)ItemRarity.Common);
        stack.Add(1, new Vector2(104f, 101f), new Vector2(208f, 296f), 90f, (int)ItemRarity.Epic);

        stack.Solve();

        LootLine[] lines = stack.Lines.ToArray();
        lines.Select(static l => l.Source).Should().Equal(1, 0);
        lines[0].Bottom.Should().Be(290f, "6 px over the higher icon, the rarest next to the heap");
        lines[1].Bottom.Should().Be(290f - LootLabelStack.LineStep);
        LootLabelRenderer.ColorOf(ItemRarity.Common).Should().Be(new ColorRgba(236, 240, 245));
        LootLabelRenderer.ColorOf(ItemRarity.Uncommon).Should().Be(new ColorRgba(92, 184, 104));
        LootLabelRenderer.ColorOf(ItemRarity.Rare).Should().Be(new ColorRgba(76, 146, 230));
        LootLabelRenderer.ColorOf(ItemRarity.Epic).Should().Be(new ColorRgba(176, 104, 226));
        LootLabelRenderer.ColorOf(ItemRarity.Legendary).Should().Be(new ColorRgba(238, 160, 52));
    }

    [Fact]
    public void Loot_names_placed_this_frame_draw_after_the_drops_have_gone()
    {
        StillWorld world = new();
        world.Entities.Clear();
        world.Add(6UL, EntityKind.LootDrop, "Loot", world.LocalPlayerInterpolatedPosition + new Vector2(32f, 32f), 2, loot: 3);
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using GeometryBatch geometry = new(device);
        using SpriteBatch sprites = new(device);
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 1f);
        using GameFontSet fonts = new(font);
        LootLabelLayout names = new(new LootDropTracker());
        new OverlayLayout(names).Layout(
            TestOverlay.Frame(new CombatFeedbackTracker(), new CameraRig2D(new Camera2D(1280, 720), false), fonts) with { Art = HeroArt.Library },
            world.Figures(), world.Own(), world.Roll());
        names.Lines.Length.Should().Be(1);

        world.Entities.Clear(); // picked up between the layout and the draw calls

        geometry.Begin();
        sprites.Begin();
        LootLabelRenderer.DrawGeometry(geometry, names, fonts, world);
        LootLabelRenderer.DrawText(sprites, names, fonts, world);
        sprites.End();
        geometry.End();
    }

    [Fact]
    public void A_heap_names_four_drops_and_counts_the_rest()
    {
        LootLabelStack stack = new();
        for (int i = 0; i < 7; i++)
        {
            stack.Add(i, new Vector2(100f + i, 100f), new Vector2(200f, 300f), 60f, 0);
        }

        stack.Solve();

        stack.Lines.Length.Should().Be(5);
        stack.Lines[4].Source.Should().Be(-1);
        stack.Lines[4].More.Should().Be(3);
        stack.Lines[4].Bottom.Should().BeLessThan(stack.Lines[3].Bottom);
    }

    [Fact]
    public void Names_of_two_heaps_side_by_side_do_not_cross()
    {
        LootLabelStack stack = new();
        stack.Add(0, new Vector2(100f, 100f), new Vector2(200f, 300f), 90f, 0);
        stack.Add(1, new Vector2(140f, 100f), new Vector2(250f, 300f), 90f, 0);

        stack.Solve();
        NameplatePlacement placement = new();
        int south = placement.Add(stack.Heaps[0].Block, stack.Heaps[0].Feet, PlatePriority.Loot, 1f, PlateSeat.None);
        int north = placement.Add(stack.Heaps[1].Block, stack.Heaps[1].Feet, PlatePriority.Loot, 2f, PlateSeat.None);
        OverlayReserve reserve = default;
        placement.Solve(in reserve, Frame);

        placement.IsShown(south).Should().BeTrue();
        placement.IsShown(north).Should().BeTrue();
        placement.RectOf(south).Overlaps(placement.RectOf(north)).Should().BeFalse();
    }

    [Theory]
    [InlineData(200f, 300f)] // The hero stands south of the thing.
    [InlineData(200f, 180f)] // The hero stands north of it.
    [InlineData(150f, 240f)] // The hero stands beside it.
    public void A_prompt_covers_neither_the_thing_nor_the_hero(float heroX, float heroY)
    {
        RectangleF thing = new(188f, 230f, 24f, 40f);
        RectangleF hero = new(heroX - 11f, heroY - 18f, 22f, 36f);
        InteractionPrompt prompt = new(InteractionKind.Trade, thing, hero);

        RectangleF placed = prompt.Place(110f, 24f);

        placed.Overlaps(in thing).Should().BeFalse();
        placed.Overlaps(in hero).Should().BeFalse();
    }

    [Fact]
    public void A_prompt_stands_eight_pixels_under_its_thing_when_nothing_is_there()
    {
        InteractionPrompt prompt = new(InteractionKind.Trade, new RectangleF(188f, 230f, 24f, 40f), default);

        prompt.Place(100f, 24f).Should().Be(new RectangleF(150f, 278f, 100f, 24f));
    }

    [Fact]
    public void A_crown_over_the_head_fades_though_the_feet_are_outside()
    {
        HeroSight sight = new();
        // The feet are at y 120, far under the crown; only the head reaches into it.
        RectangleF hero = new(0f, 85f, 22f, 35f);
        RectangleF crown = new(-20f, 40f, 70f, 50f);
        byte alpha = 255;

        for (int i = 0; i < 4; i++)
        {
            sight.BeginFrame(0.04f, hero);
            alpha = sight.Over(1UL, in crown);
        }

        alpha.Should().Be((byte)MathF.Round(HeroSight.Faded * 255f), "160 ms fade it to 35 percent");
        sight.BeginFrame(0.16f, default);
        sight.Over(1UL, in crown).Should().Be(255, "it comes back");
    }

    [Fact]
    public void A_trunk_fades_only_while_the_feet_are_north_of_its_foot()
    {
        HeroSight sight = new();
        RectangleF trunk = new(0f, 60f, 20f, 60f);

        sight.BeginFrame(0.2f, new RectangleF(0f, 90f, 22f, 35f));
        sight.Trunk(1UL, in trunk, footY: 120f).Should().Be(255, "the hero stands south of the foot");
        sight.BeginFrame(0.2f, new RectangleF(0f, 70f, 22f, 35f));
        sight.Trunk(2UL, in trunk, footY: 120f).Should().BeLessThan(255);
    }

    [Fact]
    public void The_crown_of_an_oak_is_boxed_as_it_is_drawn()
    {
        MapProp oak = MapProp.Create(
            MapPropKind.OakTree,
            new PropSite((0, 0), new Vector2(100f, 100f)),
            24f,
            isSolid: true,
            new PropColors(Primary: 0x166534FF, Secondary: 0x78350FFF));

        RectangleF crown = Carbon.App.VectorArt.Rendering.Props.PropStance.CrownBox(in oak, HeroArt.Library);

        crown.Width.Should().BeInRange(30f, 90f);
        (crown.Y + crown.Height).Should().BeLessThan(oak.GroundFootprintY);
    }

    private static RemoteEntityView Monster(ulong id, Vector2 position) =>
        new(id, EntityKind.Monster, "Slime", position, Vector2.Zero, 7f, 5f, 10f, Level: 2);

    private static OverlayLayout LayOut(StillWorld world, out CameraRig2D camera, int frames)
    {
        CombatFeedbackTracker feedback = new();
        camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(world.LocalPlayerInterpolatedPosition);
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), 1f);
        using GameFontSet fonts = new(font);
        OverlayLayout layout = new(new LootLabelLayout(new LootDropTracker()));
        for (int frame = 1; frame <= frames; frame++)
        {
            layout.Layout(TestOverlay.Frame(feedback, camera, fonts, frame * Frame) with { Art = HeroArt.Library, RealmTitles = true }, world.Figures(), world.Own(), world.Roll());
        }

        return layout;
    }
}
