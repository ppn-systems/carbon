// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.Overlays.Plates;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>One placement for plates and loot names (prompt 317): air between them, small moves, nothing on a face or the hero.</summary>
public sealed class OverlayPlacementTests
{
    private const float Air = 4f;

    private static readonly Vector2 s_hero = new(40f * 32f, 40f * 32f);

    [Fact]
    public void Two_neighbours_keep_air_between_their_names()
    {
        for (float apart = 40f; apart <= 90f; apart += 1f)
        {
            StillWorld world = Crowd(
                Villager(1UL, "Village Merchant", new Vector2(-100f, -100f)),
                Villager(2UL, "General Trader", new Vector2(-100f + apart, -100f)));
            using GameFontSet fonts = Fonts(out BitmapFont font);
            using BitmapFont owned = font;
            PlacedOverlays overlays = new(world, fonts);

            overlays.Run(40);
            Dictionary<ulong, RectangleF> plates = overlays.Plates();

            plates.Should().ContainKeys(1UL, 2UL);
            Grown(plates[1UL], Air - 0.5f).Overlaps(plates[2UL]).Should().BeFalse($"{apart} apart: {plates[1UL]} and {plates[2UL]}");
        }
    }

    [Fact]
    public void A_plate_steps_aside_no_further_than_it_must()
    {
        int stepped = 0;
        for (float apart = 40f; apart <= 90f; apart += 1f)
        {
            StillWorld world = Crowd(
                Villager(1UL, "Village Merchant", new Vector2(-100f, -100f)),
                Villager(2UL, "General Trader", new Vector2(-100f + apart, -100f)));
            using GameFontSet fonts = Fonts(out BitmapFont font);
            using BitmapFont owned = font;
            PlacedOverlays overlays = new(world, fonts);
            overlays.Run(40);
            Dictionary<ulong, RectangleF> plates = overlays.Plates();
            RectangleF first = plates[1UL];
            RectangleF second = plates[2UL];
            float head = overlays.Camera.Camera.WorldToScreen(world.Entities[0].Position.X < world.Entities[1].Position.X
                ? world.Entities[0].Position : world.Entities[1].Position).X;
            float left = overlays.Camera.Camera.WorldToScreen(world.Entities[0].Position).X;
            float right = overlays.Camera.Camera.WorldToScreen(world.Entities[1].Position).X;
            float overlap = ((first.Width + second.Width) * 0.5f) + Air - (right - left);
            _ = head;
            if (overlap <= 1f || overlap > MathF.Min(first.Width, second.Width) / 3f)
            {
                continue;
            }

            stepped++;
            float gapRow = MathF.Abs(first.Y - second.Y);
            gapRow.Should().BeLessThan(1f, $"{apart} apart: a short step keeps the row");
            MathF.Abs(second.X - (first.X + first.Width) - Air).Should().BeLessThanOrEqualTo(1.5f, $"{apart} apart: {first} {second}");
        }

        stepped.Should().BeGreaterThan(3);
    }

    [Fact]
    public void Two_who_walk_past_each_other_never_swap_places_twice()
    {
        StillWorld world = Crowd(
            Player(1UL, "Bartholomew", new Vector2(-120f, -110f)),
            Player(2UL, "Anastasia", new Vector2(120f, -112f)));
        using GameFontSet fonts = Fonts(out BitmapFont font);
        using BitmapFont owned = font;
        PlacedOverlays overlays = new(world, fonts);
        Dictionary<ulong, Vector2> offsets = [];
        Dictionary<ulong, int> sides = [];
        Dictionary<ulong, int> flips = [];

        for (int frame = 0; frame < 240; frame++)
        {
            for (int i = 0; i < 2; i++)
            {
                RemoteEntityView walker = world.Entities[i];
                world.Entities[i] = walker with { Position = walker.Position + new Vector2(i == 0 ? 1f : -1f, 0f) };
            }

            overlays.Run(1);
            foreach ((ulong id, RectangleF box) in overlays.Plates().Where(static p => p.Key != ulong.MaxValue))
            {
                Vector2 at = overlays.Camera.Camera.WorldToScreen(world.Entities[(int)id - 1].Position);
                Vector2 offset = new(box.X + (box.Width * 0.5f) - at.X, box.Y - at.Y);
                if (offsets.TryGetValue(id, out Vector2 before))
                {
                    Vector2.Distance(before, offset).Should().BeLessThan(24f, $"frame {frame}: plate {id} jumped from {before} to {offset}");
                }

                offsets[id] = offset;
                int side = MathF.Abs(offset.X) <= 3f ? 0 : Math.Sign(offset.X);
                if (side != 0 && sides.TryGetValue(id, out int held) && held != side)
                {
                    flips[id] = flips.GetValueOrDefault(id) + 1;
                }

                if (side != 0)
                {
                    sides[id] = side;
                }
            }
        }

        flips.Values.Should().OnlyContain(static n => n <= 1);
    }

    [Theory]
    [InlineData(1UL, 52f)] // another's face one row up: the plate goes on to the second
    [InlineData(2UL, 76f)] // its own face there is no reason to
    public void A_plate_prefers_a_place_that_covers_no_face(ulong faceOf, float y)
    {
        NameplatePlacement placement = new();
        placement.Clear(OverlayScale.One);
        RectangleF own = new(0f, 100f, 60f, 20f);
        placement.AddFace(faceOf, new RectangleF(20f, 78f, 22f, 16f));
        _ = placement.Add(in own, 130f, PlatePriority.Near, 1f, PlateSeat.None);
        int second = placement.Add(in own, 130f, PlatePriority.Near, 2f, PlateSeat.None, owner: 2UL);
        OverlayReserve reserve = default;

        placement.Solve(in reserve, PlacedOverlays.Frame);

        placement.RectOf(second).Y.Should().Be(y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_loot_name_lies_on_no_plate_and_not_on_the_hero(bool atTheirFeet)
    {
        StillWorld world = new();
        world.StandHero(s_hero);
        world.Entities.Clear();
        Vector2 villager = s_hero + new Vector2(30f, -10f);
        world.Entities.Add(Villager(1UL, "Village Merchant", villager - s_hero));
        Vector2 drop = atTheirFeet ? s_hero + new Vector2(2f, 6f) : villager + new Vector2(0f, 4f);
        world.Entities.Add(new RemoteEntityView(2UL, EntityKind.LootDrop, "Iron Sword", drop, Vector2.Zero, 4f, 0f, 0f, LootCount: 1));
        using GameFontSet fonts = Fonts(out BitmapFont font);
        using BitmapFont owned = font;
        PlacedOverlays overlays = new(world, fonts);

        overlays.Run(40);

        RectangleF hero = overlays.Hero();
        List<RectangleF> quads = overlays.Loot("Iron Sword");
        quads.Should().NotBeEmpty();
        foreach (RectangleF quad in quads)
        {
            quad.Overlaps(hero).Should().BeFalse($"the name {quad} lies on the hero {hero}");
            foreach (RectangleF plate in overlays.Plates().Values)
            {
                quad.Overlaps(plate).Should().BeFalse($"the name {quad} lies on the plate {plate}");
            }
        }
    }

    [Theory]
    [InlineData(4f)]
    [InlineData(18f)]
    public void A_heap_on_the_hero_is_named_below_their_feet(float south)
    {
        StillWorld world = new();
        world.StandHero(s_hero);
        world.Entities.Clear();
        string[] names = ["Iron Sword", "Crystal Bow", "Gold", "Wood", "Abyss Crown"];
        for (int i = 0; i < names.Length; i++)
        {
            Vector2 drop = s_hero + new Vector2(i - 2f, south);
            world.Entities.Add(new RemoteEntityView((ulong)i + 2UL, EntityKind.LootDrop, names[i], drop, Vector2.Zero, 4f, 0f, 0f, LootCount: 1));
        }

        using GameFontSet fonts = Fonts(out BitmapFont font);
        using BitmapFont owned = font;
        PlacedOverlays overlays = new(world, fonts);

        overlays.Run(40);

        RectangleF hero = overlays.Hero();
        List<RectangleF> quads = overlays.Loot(names);
        quads.Should().NotBeEmpty();
        quads.Should().OnlyContain(quad => quad.Y >= hero.Y + hero.Height, $"the hero is {hero}");
    }

    private static RectangleF Grown(RectangleF rect, float by) => new(rect.X - by, rect.Y - by, rect.Width + (by * 2f), rect.Height + (by * 2f));

    private static StillWorld Crowd(params RemoteEntityView[] actors)
    {
        StillWorld world = new();
        world.StandHero(s_hero);
        world.Entities.Clear();
        world.Entities.AddRange(actors);
        return world;
    }

    private static RemoteEntityView Villager(ulong id, string name, Vector2 fromHero) =>
        new(id, EntityKind.Npc, name, s_hero + fromHero, Vector2.Zero, 7f, 10f, 10f);

    private static RemoteEntityView Player(ulong id, string name, Vector2 fromHero) =>
        new(id, EntityKind.Player, name, s_hero + fromHero, Vector2.Zero, 7f, 10f, 10f);

    private static GameFontSet Fonts(out BitmapFont font)
    {
        font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(GameText.Current.Locales[0]), 1f);
        return new GameFontSet(font);
    }
}
