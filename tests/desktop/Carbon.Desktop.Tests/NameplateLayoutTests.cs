// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.Overlays.LootAndFishing;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Testing;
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

        plates.Should().HaveCount(2).And.OnlyContain(p => p.Shows.Level);
        far.Should().Contain(p => p.Id == 3UL, "a villager under the pointer is named beyond its usual radius");
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Layout_ASmithBehindAWall_OffersNoForge(bool wall, bool offers)
    {
        ChunkWorld2D ground = FlatGround.Plain(reach: 8);
        if (wall)
        {
            ground.Buildings.ForcePlaceStructure(1, 0, StructureKind.StoneWall);
        }

        RemoteEntityView smith = new(3UL, EntityKind.Npc, "Smith", new Vector2(80f, 16f), Vector2.Zero, 7f, 10f, 10f);
        using BitmapFont font = Bake(1f);
        using GameFontSet fonts = new(font);

        NameplatePlate plate = Layout([smith], 3UL, null, fonts, world =>
        {
            world.ChunkWorld.Returns(ground);
            world.LocalPlayerInterpolatedPosition.Returns(new Vector2(16f, 16f));
            world.GetNpcCapabilities(Arg.Any<ushort>()).Returns(NpcCapabilities.ForgeArtisan);
        }).Single();

        (plate.Title!.Realm == GameText.Format("hud.nameplate.forge")).Should().Be(offers);
    }

    [Fact]
    public void Layout_ATargetedBoss_KeepsItsThreeDiamonds()
    {
        using BitmapFont font = Bake(1f);
        using GameFontSet fonts = new(font);

        NameplatePlate plate = Layout([Monster(1UL, Vector2.Zero, MonsterRank.Boss)], 1UL, null, fonts).Single();

        plate.Shows.Diamonds.Should().Be(3);
    }

    [Fact]
    public void RowQuad_OfABossName_IsMeasuredInTheDisplayFontItIsDrawnIn()
    {
        using BitmapFont ui = Bake(1f);
        using BitmapFont display = Bake(2f);
        using GameFontSet fonts = new(ui, display, ui, ui);

        NameplatePlate plate = Layout([Monster(1UL, Vector2.Zero, MonsterRank.Boss)], 1UL, null, fonts).Single();

        float level = display.MeasureString(plate.Title!.Lead, TextLayoutOptions.Default, 1f).Width;
        float name = display.MeasureString(plate.Title.Name, TextLayoutOptions.Default, 1f).Width;
        plate.NameFont.Should().BeSameAs(display);
        plate.RowQuad(titleRow: false).Width.Should().Be(MathF.Ceiling(level + NameplatePlate.LeadGap + name + (NameplatePlate.QuadPad * 2f)));
    }

    [Fact]
    public void LootLabel_OfAnUpgradedDrop_IsShadedForTheFontItIsDrawnIn()
    {
        using BitmapFont ui = Bake(1f);
        using BitmapFont arcane = Bake(2f);
        RemoteEntityView drop = new(9UL, EntityKind.LootDrop, "Iron Sword", Vector2.Zero, Vector2.Zero, 4f, 0f, 0f, WeaponUpgradeLevel: 3);

        using GameFontSet fonts = new(ui, ui, arcane, ui);

        BitmapFont drawnIn = LootLabelText.FontOf(in drop, fonts);
        RectangleF quad = LootLabelRenderer.QuadOf(Vector2.Zero, "+3 Iron Sword", drawnIn, OverlayScale.One);

        drawnIn.Should().BeSameAs(arcane);
        quad.Width.Should().Be(MathF.Ceiling(arcane.MeasureString("+3 Iron Sword", TextLayoutOptions.Default, 1f).Width + 8f));
    }

    private static RemoteEntityView Monster(ulong id, Vector2 position, MonsterRank rank) =>
        new(id, EntityKind.Monster, "Gnoll Warchief", position, Vector2.Zero, 7f, 10f, 10f, Rank: rank, Level: 4);

    private static IReadOnlyList<NameplatePlate> Layout(
        RemoteEntityView[] actors, ulong locked, Vector2? pointer, GameFontSet fonts, Action<IWorldReadModel>? more = null)
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.RemoteEntities.Returns(actors);
        world.LockedTargetNetworkId.Returns(locked);
        more?.Invoke(world);
        CombatFeedbackTracker feedback = new();
        feedback.Update(world, world, world.Events, 0.016f, 0f, pointer);
        CameraRig2D camera = new(new Camera2D(1280, 720), false);
        camera.SnapTo(Vector2.Zero);
        OverlayLayout layout = new(new LootLabelLayout(new LootDropTracker()));

        // A second frame, past the 150 ms fade.
        for (int frame = 1; frame <= 3; frame++)
        {
            layout.Layout(TestOverlay.Frame(feedback, camera, fonts, frame * 0.1f), world.Figures(), world.Own(), world.Roll());
        }

        return layout.Plates.ToArray();
    }

    private static BitmapFont Bake(float scale)
    {
        LocaleInfo locale = GameText.Current.Locales.Single(static info => info.Code == "en");
        return TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(locale), scale);
    }
}
