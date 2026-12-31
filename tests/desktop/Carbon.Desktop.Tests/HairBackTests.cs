// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Characters.Face;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 382: short hair seen from behind is a head of hair, with ears at its sides and a nape in locks.</summary>
public sealed class HairBackTests
{
    private const byte Crop = 0;
    private const byte Spiky = 1;

    private static readonly Vector2 s_foot = new(100f, 100f);

    [Theory]
    [InlineData(Crop)]
    [InlineData(Spiky)]
    public void The_nape_ends_in_locks(byte style)
    {
        using HeadlessGeometry drawn = Draw(style);

        // Three tips with a notch between each pair, in design units across the nape.
        float[] tips = [-5f, -0.5f, 5f];
        float[] notches = [-2.5f, 2.5f];

        for (int i = 0; i < notches.Length; i++)
        {
            float notch = LowestHair(drawn, notches[i]);
            (LowestHair(drawn, tips[i]) - notch).Should().BeGreaterThan(0.75f, $"the lock left of notch {i} hangs below it");
            (LowestHair(drawn, tips[i + 1]) - notch).Should().BeGreaterThan(0.75f, $"the lock right of notch {i} hangs below it");
        }
    }

    [Theory]
    [InlineData(Crop)]
    [InlineData(Spiky)]
    public void An_ear_shows_at_each_side(byte style)
    {
        using HeadlessGeometry drawn = Draw(style);
        uint skin = CharacterPalette.Default.Skin.PackedValue;

        TopColour.At(drawn, s_foot + new Vector2(-7.8f, -26.5f)).Should().Be(skin);
        TopColour.At(drawn, s_foot + new Vector2(7.8f, -26.5f)).Should().Be(skin);
    }

    // How far down the hair comes in one column, in design units from the feet.
    private static float LowestHair(HeadlessGeometry drawn, float x)
    {
        float lowest = -30f;
        for (float y = -30f; y <= -18f; y += 0.25f)
        {
            lowest = TopColour.At(drawn, s_foot + new Vector2(x, y)) != 0U ? y : lowest;
        }

        return lowest;
    }

    // The hair alone, one design unit to a batch unit.
    private static HeadlessGeometry Draw(byte style)
    {
        HeadlessGeometry drawn = new(1.5f);
        BonePose still = new() { ScaleX = 1f, ScaleY = 1f };
        CharacterPalette palette = CharacterPalette.Default with { HairPart = style };
        HairRenderer.DrawOver(
            drawn.Batch, HeroArt.Rig("base_hero.cvg.json"), in still, s_foot, 1f, 1f, RigView.Back, float.NegativeInfinity, in palette, 0f);
        return drawn;
    }
}
