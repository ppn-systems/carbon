// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.Rendering.Effects.Forge.Outcomes;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Items.Enchanting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What Reduce Motion, Reduce Flashes and Low take from the smithy's stage.</summary>
public sealed class SmithStageSettingsTests
{
    private static readonly StageStyle s_still = SmithStageShots.Full with { ReduceMotion = true };
    private static readonly StageStyle s_calm = SmithStageShots.Full with { ReduceFlashes = true };
    private static readonly StageStyle s_low = SmithStageShots.Full with { Quality = GraphicsQuality.Low };

    [Fact]
    public void Choreography_ABlow_DipsTheItemAndShakesTheStage()
    {
        StageStyle style = SmithStageShots.Full;

        HammerBeat blow = HammerChoreography.Charge(0.31f, in style);

        blow.Should().Be(new HammerBeat(HammerPose.Struck, 1, 1));
    }

    [Fact]
    public void Choreography_ReduceMotion_NeverDipsOrShakes()
    {
        StageStyle style = s_still;
        for (float time = 0f; time < 1.6f; time += SmithStageShots.Frame)
        {
            foreach (EnhancementOutcome outcome in Enum.GetValues<EnhancementOutcome>())
            {
                HammerBeat answer = HammerChoreography.Outcome(time, outcome, in style);
                (answer.Dip, answer.Shake).Should().Be((0, 0));
            }

            HammerBeat charge = HammerChoreography.Charge(time, in style);
            HammerBeat mend = HammerChoreography.Mend(time, in style);
            (charge.Dip, charge.Shake, mend.Dip, mend.Shake).Should().Be((0, 0, 0, 0));
        }
    }

    [Fact]
    public void Draw_ASuccess_RaisesTheItemUnlessMotionIsReduced()
    {
        CompiledItemVectorArt sword = SmithStageShots.Sword();
        HashSet<uint> colours = ItemColours(sword, SmithStageShots.Level + 1);
        using HeadlessGeometry geometry = new();

        SmithStageShots.Forge(geometry, sword, EnhancementOutcome.Success, 1f, SmithStageShots.Full);
        float raised = Box(geometry, colours).Y;
        geometry.Clear();
        SmithStageShots.Forge(geometry, sword, EnhancementOutcome.Success, 1f, s_still);
        float still = Box(geometry, colours).Y;

        (still - raised).Should().Be(SuccessPainter.Rise * StageCanvas.CellOf(SmithStageShots.Stage));
    }

    [Fact]
    public void Draw_ABrokenItem_FliesApartUnlessMotionIsReduced()
    {
        CompiledItemVectorArt sword = SmithStageShots.Sword();
        HashSet<uint> colours = ItemColours(sword, SmithStageShots.Level);
        ItemCells cells = new();
        ItemRasterizer.Rasterize(cells, sword, SmithStageShots.Level);
        float whole = (cells.Bottom - cells.Top) * StageCanvas.CellOf(SmithStageShots.Stage);
        using HeadlessGeometry geometry = new();

        SmithStageShots.Forge(geometry, sword, EnhancementOutcome.Destroyed, 1.2f, SmithStageShots.Full);
        RectangleF flown = Box(geometry, colours);
        geometry.Clear();
        SmithStageShots.Forge(geometry, sword, EnhancementOutcome.Destroyed, 1.2f, s_still);
        RectangleF stayed = Box(geometry, colours);

        flown.Height.Should().BeGreaterThan(whole * 1.5f, "the pieces fall to the anvil and the floor");
        stayed.Height.Should().BeLessThanOrEqualTo(whole + StageCanvas.CellOf(SmithStageShots.Stage), "the pieces only step apart");
    }

    [Fact]
    public void Sparks_ByTheSettings_AreNoneStillAndAtMostEightOnLow()
    {
        SmithStageShots.Full.Sparks(18).Should().Be(18);
        s_still.Sparks(18).Should().Be(0);
        s_low.Sparks(18).Should().Be(8);
        s_low.Sparks(5).Should().Be(5);
    }

    [Theory]
    [InlineData(GraphicsQuality.High, 9, 18)]
    [InlineData(GraphicsQuality.Low, 1, 8)]
    public void Draw_ABurstOfSparks_ThrowsAsManyAsTheQualityAllows(GraphicsQuality quality, int fewest, int most)
    {
        using HeadlessGeometry geometry = new();

        SmithStageShots.Forge(geometry, SmithStageShots.Sword(), EnhancementOutcome.Destroyed, 0.07f, SmithStageShots.Full with { Quality = quality });

        (Count(geometry, ForgePalette.FireCore) / 4).Should().BeInRange(fewest, most);
    }

    [Fact]
    public void Draw_ASuccess_BurstsAndRainsOnlyWhenAllowed()
    {
        using HeadlessGeometry geometry = new();
        CompiledItemVectorArt sword = SmithStageShots.Sword();
        ColorRgba burst = ForgePalette.Gold.WithAlpha(46);

        SmithStageShots.Forge(geometry, sword, EnhancementOutcome.Success, 0.01f, SmithStageShots.Full);
        int bursting = CountAlike(geometry, burst);
        geometry.Clear();
        SmithStageShots.Forge(geometry, sword, EnhancementOutcome.Success, 0.01f, s_calm);
        int calm = CountAlike(geometry, burst);
        geometry.Clear();
        SmithStageShots.Forge(geometry, sword, EnhancementOutcome.Success, 1f, SmithStageShots.Full);
        int raining = Count(geometry, ForgePalette.Gold);
        geometry.Clear();
        SmithStageShots.Forge(geometry, sword, EnhancementOutcome.Success, 1f, s_low);
        int low = Count(geometry, ForgePalette.Gold);

        bursting.Should().BeGreaterThan(0);
        calm.Should().Be(0);
        raining.Should().BeGreaterThan(0);
        low.Should().Be(0);
    }

    [Theory]
    [InlineData(false, 22)]
    [InlineData(true, 11)]
    public void Draw_TheForgeLight_IsHalfWithReducedFlashes(bool reduceFlashes, int alpha)
    {
        using HeadlessGeometry geometry = new();

        SmithStageShots.Forge(
            geometry, SmithStageShots.Sword(), EnhancementOutcome.None, 0f, SmithStageShots.Full with { ReduceFlashes = reduceFlashes });

        Count(geometry, ForgePalette.Fire.WithAlpha((byte)alpha)).Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData(EnhancementOutcome.Success, 6, SuccessPainter.TurnsAt, false, true)]
    [InlineData(EnhancementOutcome.Downgrade, 7, DowngradePainter.TurnsAt, true, false)]
    public void Draw_TheRim_TakesTheNewLevelWhenTheItemTurns(EnhancementOutcome outcome, int level, float turnsAt, bool before, bool after)
    {
        CompiledItemVectorArt sword = SmithStageShots.Sword();
        ColorRgba rim = StageItem.RimOf(7, default, 0f, SmithStageShots.Full);
        using HeadlessGeometry geometry = new();
        bool Rimmed(float time)
        {
            geometry.Clear();
            ForgeEnhancementVfx vfx = new();
            vfx.Preview(outcome, time, freeze: true);
            vfx.Draw(geometry.Batch, SmithStageShots.Of(sword, SmithStageShots.Full, (byte)level));
            return Count(geometry, rim) > 0;
        }

        Rimmed(turnsAt - 0.02f).Should().Be(before);
        Rimmed(turnsAt + 0.02f).Should().Be(after);
    }

    [Theory]
    [InlineData(false, GraphicsQuality.High, false)]
    [InlineData(true, GraphicsQuality.High, true)]
    [InlineData(false, GraphicsQuality.Low, true)]
    public void RimOf_ReducedFlashesOrLow_StandsStill(bool reduceFlashes, GraphicsQuality quality, bool still)
    {
        StageStyle style = new(quality, ReduceMotion: false, reduceFlashes);
        EnchantGlow mixed = new(2, EnchantAuraKind.Mixed);

        ColorRgba breath = StageItem.RimOf(10, default, 0.7f, in style);
        ColorRgba aura = StageItem.RimOf(10, mixed, 1.5f, in style);

        breath.Equals(StageItem.RimOf(10, default, 0f, in style)).Should().Be(still);
        aura.Equals(StageItem.RimOf(10, mixed, 0f, in style)).Should().Be(still);
    }

    [Theory]
    [InlineData(false, 200)]
    [InlineData(true, 70)]
    public void FlashAlpha_OfARepairedBar_FollowsReducedFlashes(bool reduceFlashes, int alpha)
    {
        RepairVfx vfx = new();
        vfx.Preview(true, 0.3f, 1f, 0.271f, freeze: true);

        ((int)vfx.FlashAlpha(reduceFlashes)).Should().BeInRange(alpha - 2, alpha);
    }

    // The colours only the item wears: those of its cells that the empty stage does not use.
    private static HashSet<uint> ItemColours(CompiledItemVectorArt art, int level)
    {
        ItemCells cells = new();
        ItemRasterizer.Rasterize(cells, art, (byte)level);
        HashSet<uint> colours = [];
        for (int row = cells.Top; row < cells.Bottom; row++)
        {
            for (int column = cells.Left; column < cells.Right; column++)
            {
                if (cells.KindAt(column, row) == CellKind.Body)
                {
                    _ = colours.Add(cells.ColorAt(column, row).PackedValue);
                }
            }
        }

        using HeadlessGeometry geometry = new();
        new ForgeEnhancementVfx().Draw(geometry.Batch, SmithStageShots.Of(null, SmithStageShots.Full));
        foreach (VertexColor vertex in geometry.Vertices)
        {
            _ = colours.Remove(vertex.Color);
        }

        colours.Should().NotBeEmpty("the test follows the item by its own colours");
        return colours;
    }

    private static RectangleF Box(HeadlessGeometry geometry, HashSet<uint> colours)
    {
        float left = float.MaxValue;
        float top = float.MaxValue;
        float right = float.MinValue;
        float bottom = float.MinValue;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            if (colours.Contains(vertex.Color))
            {
                left = MathF.Min(left, vertex.Position.X);
                top = MathF.Min(top, vertex.Position.Y);
                right = MathF.Max(right, vertex.Position.X);
                bottom = MathF.Max(bottom, vertex.Position.Y);
            }
        }

        return new RectangleF(left, top, right - left, bottom - top);
    }

    private static int Count(HeadlessGeometry geometry, ColorRgba color)
    {
        int count = 0;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            if (vertex.Color == color.PackedValue)
            {
                count++;
            }
        }

        return count;
    }

    // Same hue, any alpha up to the colour's own: a fading fill of it.
    private static int CountAlike(HeadlessGeometry geometry, ColorRgba color)
    {
        int count = 0;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            if ((vertex.Color & 0xFFFFFF) == (color.PackedValue & 0xFFFFFF) && (vertex.Color >> 24) <= color.A)
            {
                count++;
            }
        }

        return count;
    }
}
