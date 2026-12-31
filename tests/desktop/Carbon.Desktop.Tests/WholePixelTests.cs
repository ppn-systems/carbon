// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.Overlays.LootAndFishing;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class WholePixelTests
{
    [Theory]
    [InlineData(0.75f)]
    [InlineData(0.875f)]
    [InlineData(1f)]
    [InlineData(1.25f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    public void Everything_over_the_world_stands_on_whole_pixels(float ui)
    {
        OverlayScale scale = new(ui);
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        RemoteEntityView[] actors =
        [
            new(1UL, EntityKind.Monster, "Gnoll", new Vector2(-70.3f, 11.7f), Vector2.Zero, 7f, 6f, 10f, Rank: MonsterRank.Elite, Level: 4),
            new(2UL, EntityKind.Player, "Linh Nhi", new Vector2(63.9f, -20.4f), Vector2.Zero, 7f, 5f, 10f),
        ];
        world.RemoteEntities.Returns(actors);
        world.LockedTargetNetworkId.Returns(1UL);
        CombatFeedbackTracker feedback = new();
        feedback.Update(world, world, world.Events, 0.016f, 0f, null);
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(new Vector2(0.37f, 0.61f));
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(Locale()), ui);
        using GameFontSet fonts = new(font);
        OverlayLayout layout = new(new LootLabelLayout(new LootDropTracker()));

        for (int frame = 1; frame <= 3; frame++)
        {
            layout.Layout(TestOverlay.Frame(feedback, camera, fonts, frame * 0.1f) with { Scale = scale }, world.Figures(), world.Own(), world.Roll());
        }

        int checkedPlates = 0;
        foreach (NameplatePlate plate in layout.Plates)
        {
            if (plate.Alpha <= 0f || plate.Title is null)
            {
                continue;
            }

            checkedPlates++;
            Whole(plate.CentreX, plate.Bottom, plate.BarWidth, plate.BarHeight);
            RectangleF name = plate.RowQuad(titleRow: false);
            RectangleF title = plate.RowQuad(titleRow: true);
            Whole(name.X, name.Y, name.Width, name.Height);
            Whole(title.X, title.Y, title.Width, title.Height);
        }

        checkedPlates.Should().BeGreaterThan(0);

        // Letters are written in units under a projection of the scale: the point must be a whole pixel again.
        Vector2 point = scale.Units(101.37f, 55.81f) * ui;
        Whole(MathF.Round(point.X, 3), MathF.Round(point.Y, 3));
        RectangleF loot = LootLabelRenderer.QuadOf(new Vector2(40f, 77f), "+3 Iron Sword", font, scale);
        Whole(loot.X, loot.Y, loot.Width, loot.Height);
        FloatingCombatText number = new(new Vector2(3.3f, 4.4f), "-12", new ColorRgba(255, 255, 255, 255), CombatTextKind.Dealt, Age: 0.5f);
        RectangleF box = CombatTextRenderer.BoxOf(in number, font, camera, scale, reduceMotion: false);
        Whole(box.X, box.Y);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    public void A_settled_number_is_drawn_at_the_size_it_was_baked(float ui)
    {
        using Silk.NET.OpenGL.GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);

        using NumberFontSet numbers = GameFontLoader.LoadNumberFonts(device, Locale(), ui);

        numbers.Medium.TexelsPerUnit.Should().Be(ui, "one texel is then one pixel under the overlays' projection");
        numbers.Large.TexelsPerUnit.Should().Be(ui);
        numbers.Large.LineHeight.Should().BeGreaterThan(numbers.Medium.LineHeight);
        CombatTextMotion.Scale(age: 0.5f, reduceMotion: false).Should().Be(1f, "a settled number is not resized");
    }

    private static LocaleInfo Locale() => GameText.Current.Locales.Single(static locale => locale.Code == "vi");

    private static void Whole(params ReadOnlySpan<float> pixels)
    {
        foreach (float value in pixels)
        {
            value.Should().Be(MathF.Round(value));
        }
    }
}
