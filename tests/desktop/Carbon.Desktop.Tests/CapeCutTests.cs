// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Characters.Armor;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 382: seen from behind, one cape is told from another by its cut and its work, not by its dye alone.</summary>
public sealed class CapeCutTests
{
    // Leather tunic, leather jerkin, scale coat, iron cuirass, robe.
    private const ushort Tunic = 14;
    private const ushort Jerkin = 315;
    private const ushort Scale = 319;
    private const ushort Cuirass = 18;
    private const ushort Robe = 22;

    private static readonly ColorRgba s_gold = new(0xE0, 0xB8, 0x4A, 255);
    private static readonly Vector2 s_foot = new(100f, 100f);

    [Fact]
    public void Leather_scale_and_plate_hang_in_black_shapes_of_their_own()
    {
        bool[][] hems = [.. new[] { Tunic, Scale, Cuirass, Robe }.Select(HemSilhouette)];

        for (int i = 0; i < hems.Length; i++)
        {
            for (int j = i + 1; j < hems.Length; j++)
            {
                hems[i].Zip(hems[j]).Count(p => p.First != p.Second).Should().BeGreaterThan(12, $"shapes {i} and {j}");
            }
        }

        HemSilhouette(Jerkin).Should().Equal(hems[0], "both leathers are cut alike");
    }

    [Theory]
    [InlineData(Cuirass, true)]
    [InlineData(Robe, true)]
    [InlineData(Tunic, false)]
    [InlineData(Scale, false)]
    public void Plate_and_robe_are_worked_in_gold(ushort chest, bool gilded)
    {
        using HeadlessGeometry drawn = Draw(chest);

        // Below the shoulders, where the clasp is not.
        int gold = 0;
        for (float y = -15f; y <= 0f; y += 0.5f)
        {
            for (float x = -12f; x <= 12f; x += 0.5f)
            {
                gold += TopColour.At(drawn, s_foot + new Vector2(x, y)) == s_gold.PackedValue ? 1 : 0;
            }
        }

        (gold > 20).Should().Be(gilded, $"{gold} samples of gold");
    }

    [Fact]
    public void A_swinging_lower_panel_stays_joined_to_the_shoulders()
    {
        BonePose still = new() { ScaleX = 1f, ScaleY = 1f };
        CapeSpace space = new(new Vector2(0f, -20f), in still, s_foot, 1f, 1f, 0.3f);
        Vector2[] shoulders = [new(8f, CapeSpace.JointY), new(-8f, CapeSpace.JointY), new(-9f, -4f)];
        Vector2[] lower = [.. shoulders];

        space.Lay(shoulders);
        space.Hang(lower);

        lower.Take(2).Should().Equal(shoulders.Take(2), "the two panels share their corners");
        Vector2.Distance(lower[2], shoulders[2]).Should().BeGreaterThan(2f, "what hangs below the joint still swings");
    }

    [Fact]
    public void Plate_cape_opens_below_cloth_under_its_crest()
    {
        using HeadlessGeometry drawn = Draw(Cuirass);
        uint cloth = CapeRenderer.Colours(Cuirass, HeroArt.Library).Main.PackedValue;

        TopColour.At(drawn, s_foot + new Vector2(0.1f, -9.5f)).Should().Be(cloth, "cloth lies between the crest and the notch");
        TopColour.At(drawn, s_foot + new Vector2(0.1f, -5f)).Should().Be(0U, "and the tails part below it");
    }

    [Theory]
    [InlineData(-9.3f)]
    [InlineData(9.3f)]
    public void Gold_of_a_plate_cape_lies_on_the_very_foot_of_both_tails(float x)
    {
        using HeadlessGeometry drawn = Draw(Cuirass);

        uint lowest = Enumerable.Range(0, 80)
            .Select(step => TopColour.At(drawn, s_foot + new Vector2(x, -8f + (step * 0.1f))))
            .Last(colour => colour != 0U && colour != RigInk.Outline.PackedValue);

        lowest.Should().Be(s_gold.PackedValue, "no cloth shows under the gold");
    }

    // What the cape covers from the waist down, one design unit to a batch unit.
    private static bool[] HemSilhouette(ushort chest)
    {
        using HeadlessGeometry drawn = Draw(chest);
        return
        [
            .. from row in Enumerable.Range(0, 30)
            from column in Enumerable.Range(0, 49)
            select TopColour.At(drawn, s_foot + new Vector2((column * 0.5f) - 12f, (row * 0.5f) - 10f)) != 0U,
        ];
    }

    private static HeadlessGeometry Draw(ushort chest)
    {
        HeadlessGeometry drawn = new(1.5f);
        BonePose still = new() { ScaleX = 1f, ScaleY = 1f };
        CapeRenderer.Draw(drawn.Batch, HeroArt.Rig("base_hero.cvg.json"), in still, 0f, s_foot, 1f, 1f, RigView.Back, chest, HeroArt.Library, 0f);
        return drawn;
    }
}
