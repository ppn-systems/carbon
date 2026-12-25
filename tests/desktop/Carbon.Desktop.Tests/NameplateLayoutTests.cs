// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Fonts.TrueType;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Which actors get which plate, and that shades are measured with the fonts the words are drawn in.</summary>
public sealed class NameplateLayoutTests
{
    [Fact]
    public void Layout_TargetLocked_TheActorUnderThePointerHasItsPlateToo()
    {
        RemoteEntityView locked = Monster(1UL, new Vector2(-120f, 0f), MonsterRank.Champion);
        RemoteEntityView hovered = Monster(2UL, new Vector2(120f, 0f), MonsterRank.Normal);
        RemoteEntityView villager = new(3UL, EntityKind.Npc, "Elder", new Vector2(0f, 170f), Vector2.Zero, 7f, 10f, 10f);
        using BitmapFont font = Bake(1f);
        using GameFontSet fonts = new(font);

        IReadOnlyList<NameplatePlate> plates = Layout([locked, hovered], 1UL, hovered.Position, fonts);
        IReadOnlyList<NameplatePlate> far = Layout([locked, villager], 1UL, villager.Position, fonts);

        plates.Should().HaveCount(2).And.OnlyContain(p => p.Tier == NameplateTier.Full);
        far.Should().Contain(p => p.Id == 3UL, "a villager under the pointer is named beyond its usual radius");
    }

    [Fact]
    public void Layout_ATargetedBoss_KeepsItsThreeDiamonds()
    {
        using BitmapFont font = Bake(1f);
        using GameFontSet fonts = new(font);

        NameplatePlate plate = Layout([Monster(1UL, Vector2.Zero, MonsterRank.Boss)], 1UL, null, fonts).Single();

        plate.Diamonds.Should().Be(3);
    }

    [Fact]
    public void TextQuad_OfABossName_IsMeasuredInTheDisplayFontItIsDrawnIn()
    {
        using BitmapFont ui = Bake(1f);
        using BitmapFont display = Bake(2f);
        using GameFontSet fonts = new(ui, display, ui, ui);

        NameplatePlate plate = Layout([Monster(1UL, Vector2.Zero, MonsterRank.Boss)], 1UL, null, fonts).Single();

        float level = display.MeasureString(plate.Title!.Level, TextLayoutOptions.Default, 1f).Width;
        float name = display.MeasureString(plate.Title.Name, TextLayoutOptions.Default, 1f).Width;
        plate.NameFont.Should().BeSameAs(display);
        plate.TextQuad.Width.Should().Be(level + NameplatePlate.LevelGap + name + (NameplatePlate.QuadPad * 2f));
    }

    [Fact]
    public void LootLabel_OfAnUpgradedDrop_IsShadedForTheFontItIsDrawnIn()
    {
        using BitmapFont ui = Bake(1f);
        using BitmapFont arcane = Bake(2f);
        RemoteEntityView drop = new(9UL, EntityKind.LootDrop, "Iron Sword", Vector2.Zero, Vector2.Zero, 4f, 0f, 0f, WeaponUpgradeLevel: 3);

        using GameFontSet fonts = new(ui, ui, arcane, ui);

        BitmapFont drawnIn = LootLabelRenderer.FontOf(in drop, ui, fonts);
        RectangleF quad = LootLabelRenderer.QuadOf(Vector2.Zero, "+3 Iron Sword", drawnIn);

        drawnIn.Should().BeSameAs(arcane);
        quad.Width.Should().Be(arcane.MeasureString("+3 Iron Sword", TextLayoutOptions.Default, 1f).Width + 8f);
    }

    private static RemoteEntityView Monster(ulong id, Vector2 position, MonsterRank rank) =>
        new(id, EntityKind.Monster, "Gnoll Warchief", position, Vector2.Zero, 7f, 10f, 10f, Rank: rank, Level: 4);

    private static IReadOnlyList<NameplatePlate> Layout(RemoteEntityView[] actors, ulong locked, Vector2? pointer, GameFontSet fonts)
    {
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.RemoteEntities.Returns(actors);
        world.LockedTargetNetworkId.Returns(locked);
        CombatFeedbackTracker feedback = new();
        feedback.Update(world, world, 0.016f, 0f, pointer);
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(Vector2.Zero);
        NameplateLayout layout = new();

        // A second frame, past the 150 ms fade.
        for (int frame = 1; frame <= 3; frame++)
        {
            layout.Layout(world, null, feedback, camera, fonts.Ui, fonts, 1280, 720, frame * 0.1f, 0f, default, false, null, null, -1);
        }

        return layout.Plates.ToArray();
    }

    private static BitmapFont Bake(float scale)
    {
        LocaleInfo locale = GameText.Current.Locales.Single(static info => info.Code == "en");
        return TrueTypeFontLoader.CreateFont(
            TrueTypeFontLoader.RasterizeAtScale("test", GameFontLoader.LoadFaces(locale, GameFontLoader.TryFindFontsDirectory()!), UnicodeGlyphRanges.LatinFull, scale),
            Substitute.For<ITexture>(),
            scale);
    }
}
