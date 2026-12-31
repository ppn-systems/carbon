// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Painting;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 382: what a hero carries on the shoulder or the back passes behind the head, and its head still shows.</summary>
public sealed class CarriedToolTests
{
    private const float ArtPixel = 1.5f;

    // The head ellipse of the hero rigs (6.9 by 6.4 about this height), in design units, inside its outline.
    private const float HeadHeight = -26.8f;
    private static readonly Vector2 s_head = new(6.2f, 5.7f);

    private static readonly uint[] s_shouldered = [1U, 2U, 181U, 220U, 327U, 490U];
    private static readonly uint[] s_swords = [3U, 180U, 189U];
    private static readonly Vector2 s_foot = new(200f, 200f);

    [Theory]
    [InlineData("base_hero.cvg.json")]
    [InlineData("human_female.cvg.json")]
    public void Nothing_carried_at_rest_is_painted_over_the_head(string body)
    {
        List<string> over = [];
        foreach ((uint id, Direction8 direction) in Carried())
        {
            Vector2 centre = new(0f, HeadHeight);
            int painted = Changed(body, id, direction, centre - s_head, centre + s_head,
                at => ((at - centre) / s_head).LengthSquared() <= 1f);
            if (painted > 0)
            {
                over.Add($"item {id} facing {direction}: {painted} samples");
            }
        }

        over.Should().BeEmpty();
    }

    [Theory]
    [InlineData("base_hero.cvg.json", Direction8.East, -11f, -5.5f)]
    [InlineData("base_hero.cvg.json", Direction8.West, 5.5f, 11f)]
    [InlineData("base_hero.cvg.json", Direction8.North, 7.5f, 16f)]
    [InlineData("human_female.cvg.json", Direction8.East, -11f, -5.5f)]
    [InlineData("human_female.cvg.json", Direction8.North, 7.5f, 16f)]
    public void The_head_of_a_shouldered_tool_shows_clear_of_the_hair(string body, Direction8 direction, float left, float right)
    {
        List<string> hidden = [];
        foreach (uint id in s_shouldered)
        {
            // Behind the back in profile, beside the head from behind.
            int seen = Changed(body, id, direction, new Vector2(left, -30f), new Vector2(right, -17f), static _ => true);
            if (seen < 24)
            {
                hidden.Add($"item {id}: {seen} samples");
            }
        }

        hidden.Should().BeEmpty();
    }

    [Fact]
    public void The_gripping_hand_is_as_round_as_the_free_one()
    {
        ColorRgba skin = new(245, 198, 165);
        using HeadlessGeometry drawn = new(1f);

        HeldItemRenderer.DrawFist(drawn.Batch, new Vector2(10f, 10f), 1f, skin);

        // Four art pixels across about the grip: its corners are ink, the middle of each side is hand.
        foreach (Vector2 corner in (Vector2[])[new(8.5f, 8.5f), new(11.5f, 8.5f), new(8.5f, 11.5f), new(11.5f, 11.5f)])
        {
            TopColour.At(drawn, corner).Should().Be(RigInk.Outline.PackedValue, $"{corner} is a corner");
        }

        TopColour.At(drawn, new Vector2(9.5f, 8.5f)).Should().Be(skin.PackedValue, "the top of the hand");
        TopColour.At(drawn, new Vector2(8.5f, 9.5f)).Should().Be(skin.PackedValue, "the side of the hand");
        TopColour.At(drawn, new Vector2(10.5f, 10.5f)).Should().Be(RigInk.Outline.PackedValue, "the crease of the thumb");
    }

    private static IEnumerable<(uint Item, Direction8 Direction)> Carried()
    {
        Direction8[] ways = [Direction8.East, Direction8.West, Direction8.South, Direction8.North];
        foreach (Direction8 direction in ways)
        {
            foreach (uint id in s_shouldered)
            {
                yield return (id, direction);
            }
        }

        foreach (uint id in s_swords)
        {
            yield return (id, Direction8.North);
        }
    }

    // How many samples of a box, in design units from the feet, look different with the item carried than without it.
    private static int Changed(string body, uint id, Direction8 direction, Vector2 from, Vector2 to, Func<Vector2, bool> sampled)
    {
        CompiledVectorRig hero = HeroArt.Rig(body);
        float scale = hero.WorldHeight / hero.DesignHeight;
        HeroArt.Library.TryGetItem(id, out CompiledItemVectorArt? item).Should().BeTrue();

        using HeadlessGeometry bare = new(ArtPixel);
        VectorRigRenderer.DrawEntityRig(bare.Batch, hero, s_foot, direction, "idle", 0.2f, isNormalized: false, art: HeroArt.Library);
        using HeadlessGeometry held = new(ArtPixel);
        VectorRigRenderer.DrawEntityRig(held.Batch, hero, s_foot, direction, "idle", 0.2f, isNormalized: false,
            equippedItem: item, art: HeroArt.Library);

        int changed = 0;
        for (float y = from.Y; y <= to.Y; y += 0.5f)
        {
            for (float x = from.X; x <= to.X; x += 0.5f)
            {
                if (sampled(new Vector2(x, y)) && TopColour.At(held, s_foot + (new Vector2(x, y) * scale))
                    != TopColour.At(bare, s_foot + (new Vector2(x, y) * scale)))
                {
                    changed++;
                }
            }
        }

        return changed;
    }
}
