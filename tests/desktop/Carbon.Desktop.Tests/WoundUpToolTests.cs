// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 382: a tool wound up over the head in profile passes behind the ear and leaves the eye clear.</summary>
public sealed class WoundUpToolTests
{
    private const float ArtPixel = 1.5f;

    private static readonly ColorRgba s_white = new(248, 250, 252, 255);

    private static readonly Vector2 s_foot = new(200f, 200f);

    // The moments at which the clips hold the tool highest, as acts_*_side shows them.
    [Theory]
    [InlineData("base_hero.cvg.json", ActionAnimationKind.Hammer, false, 0.29f)]
    [InlineData("base_hero.cvg.json", ActionAnimationKind.Hammer, true, 0.01f)]
    [InlineData("base_hero.cvg.json", ActionAnimationKind.Hammer, true, 0.14f)]
    [InlineData("base_hero.cvg.json", ActionAnimationKind.Hammer, true, 0.43f)]
    [InlineData("base_hero.cvg.json", ActionAnimationKind.Till, false, 0.29f)]
    [InlineData("human_female.cvg.json", ActionAnimationKind.Hammer, false, 0.29f)]
    [InlineData("human_female.cvg.json", ActionAnimationKind.Till, false, 0.29f)]
    public void The_eye_shows_at_the_top_of_the_swing(string body, ActionAnimationKind kind, bool mends, float progress)
    {
        foreach (Direction8 facing in new[] { Direction8.East, Direction8.West })
        {
            int resting = EyeSamples(body, facing, kind, mends, progress: null);

            int wound = EyeSamples(body, facing, kind, mends, progress);

            resting.Should().BeGreaterThan(0);
            wound.Should().BeGreaterThanOrEqualTo(resting * 3 / 4, $"{body} facing {facing}");
        }
    }

    // How much of the white of the eye is on top, sampled over everywhere the head goes; without a progress the hero stands.
    private static int EyeSamples(string body, Direction8 facing, ActionAnimationKind kind, bool mends, float? progress)
    {
        CompiledVectorRig hero = HeroArt.Rig(body);
        float scale = hero.WorldHeight / hero.DesignHeight;
        uint held = kind == ActionAnimationKind.Till ? 407U : mends ? 220U : 219U;
        HeroArt.Library.TryGetItem(held, out CompiledItemVectorArt? tool).Should().BeTrue();
        using HeadlessGeometry drawn = new(ArtPixel);
        if (progress is { } at)
        {
            ActionState action = new(kind, 1f, 1f - at, facing.ToVector(), held, 0, Mends: mends);
            VectorRigRenderer.DrawEntityRig(drawn.Batch, hero, s_foot, facing, ActClips.Of(kind, facing, false, mends)!, at,
                isNormalized: true, equippedItem: tool, action: action, art: HeroArt.Library);
        }
        else
        {
            VectorRigRenderer.DrawEntityRig(drawn.Batch, hero, s_foot, facing, "idle", 0.2f, isNormalized: false, art: HeroArt.Library);
        }

        // Ahead of the neck, where the eye is in profile; a tool held behind the head never reaches it.
        float ahead = facing == Direction8.East ? 1f : -1f;
        int white = 0;
        for (float y = -31f; y <= -20f; y += 0.25f)
        {
            for (float x = 0.5f; x <= 10f; x += 0.25f)
            {
                if (TopColour.At(drawn, s_foot + (new Vector2(x * ahead, y) * scale)) == s_white.PackedValue)
                {
                    white++;
                }
            }
        }

        return white;
    }
}
