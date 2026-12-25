// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Pixel skill icons (prompt 145): one outlined 16x16 table per animation kind, drawn as whole-pixel runs.</summary>
public sealed class SkillIconTests
{
    private const int MaxRuns = 60;

    private static readonly SkillAnimationArchetype[] s_kinds = Enum.GetValues<SkillAnimationArchetype>();

    [Fact]
    public void Tables_EveryKind_IsItsOwnSquareOfKnownCells()
    {
        foreach (SkillAnimationArchetype kind in s_kinds)
        {
            string[] rows = Rows(kind);
            rows.Should().HaveCount(SkillIconPixels.Size, "{0}", kind);
            rows.Should().OnlyContain(row => row.Length == SkillIconPixels.Size && row.All(c => ".oLMD".Contains(c, StringComparison.Ordinal)), "{0}", kind);
        }

        s_kinds.Select(k => string.Concat(Rows(k))).Should().OnlyHaveUniqueItems("skills are told apart by shape");
        s_kinds.Select(k => string.Concat(Rows(k).SelectMany(r => r.Select(c => c == '.' ? '.' : '#')))).Should()
            .OnlyHaveUniqueItems("and in solid black");
    }

    [Fact]
    public void Tables_EveryColouredCell_IsSurroundedByTheOutline()
    {
        foreach (SkillAnimationArchetype kind in s_kinds)
        {
            string[] rows = Rows(kind);
            for (int y = 0; y < rows.Length; y++)
            {
                for (int x = 0; x < rows[y].Length; x++)
                {
                    if (rows[y][x] is not ('L' or 'M' or 'D'))
                    {
                        continue;
                    }

                    (x > 0 && y > 0 && x < 15 && y < 15).Should().BeTrue("{0} has a coloured cell on the edge", kind);
                    new[] { rows[y][x - 1], rows[y][x + 1], rows[y - 1][x], rows[y + 1][x] }.Should().NotContain('.', "{0} at {1},{2}", kind, x, y);
                }
            }
        }
    }

    [Fact]
    public void Draw_EveryKind_UsesAtMostSixtyRunsOfWholePixels()
    {
        using GeometryCapture capture = new();
        foreach (SkillAnimationArchetype kind in s_kinds)
        {
            IReadOnlyList<VertexColor> drawn = Draw(capture, kind, ready: true);

            (drawn.Count / 4).Should().BeInRange(1, MaxRuns, "{0}", kind);
            drawn.Should().OnlyContain(v => v.Position.X == MathF.Round(v.Position.X) && v.Position.Y == MathF.Round(v.Position.Y), "{0}", kind);
        }
    }

    [Fact]
    public void Draw_NotReady_IsAtFortyFivePercentBrightness()
    {
        using GeometryCapture capture = new();

        int bright = Brightest(Draw(capture, SkillAnimationArchetype.FlameBurst, ready: true));
        int dim = Brightest(Draw(capture, SkillAnimationArchetype.FlameBurst, ready: false));

        ((float)dim / bright).Should().BeApproximately(0.45f, 0.01f);
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1280, 720)]
    [InlineData(800, 480)]
    [InlineData(640, 360)]
    public void Slots_AtEveryPanelScale_HoldTheWholeIconWithoutOverlapping(int width, int height)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(width, height);
        int icon = SkillGlyphRenderer.IconPixels(layout.Scale);
        RectangleF strip = ClassSkillsLayout.GetBarStripRect(in layout);

        for (int slot = 0; slot < HudBarLayout.SkillBarSlotCount; slot++)
        {
            RectangleF rect = ClassSkillsLayout.GetBarSlotRect(in layout, slot);
            rect.Width.Should().BeGreaterThanOrEqualTo(icon + 2);
            rect.Y.Should().BeGreaterThanOrEqualTo(strip.Y);
            rect.Bottom.Should().BeLessThanOrEqualTo(strip.Bottom);
            if (slot > 0)
            {
                rect.X.Should().BeGreaterThanOrEqualTo(ClassSkillsLayout.GetBarSlotRect(in layout, slot - 1).Right);
            }
        }

        RectangleF socket = ClassSkillsLayout.GetIconSocketRect(in layout, 0);
        RectangleF card = ClassSkillsLayout.GetCardRect(in layout, 0);
        socket.Width.Should().BeGreaterThanOrEqualTo(icon + 2);
        socket.Right.Should().BeLessThanOrEqualTo(ClassSkillsLayout.GetCardTextRect(in layout, 0).X, "the card's text starts there");
        socket.Bottom.Should().BeLessThanOrEqualTo(card.Bottom);
    }

    [Fact]
    public void SkillBar_EveryIcon_StaysInsideItsSlot()
    {
        using GeometryCapture capture = new();
        RectangleF slot = new(0f, 0f, HudBarLayout.SkillBarSlotSize, HudBarLayout.SkillBarSlotSize);
        foreach (SkillAnimationArchetype kind in s_kinds)
        {
            IReadOnlyList<VertexColor> drawn = capture.Draw(batch =>
                SkillGlyphRenderer.Draw(batch, kind, SkillBarWidget.IconCenter(in slot), new ColorRgba(240, 120, 60, 255), ready: true));

            drawn.Should().OnlyContain(v => v.Position.Y >= slot.Y && v.Position.Y <= slot.Bottom && v.Position.X >= slot.X && v.Position.X <= slot.Right, "{0}", kind);
        }
    }

    private static IReadOnlyList<VertexColor> Draw(GeometryCapture capture, SkillAnimationArchetype kind, bool ready) =>
        capture.Draw(batch => SkillGlyphRenderer.Draw(batch, kind, new Vector2(40.3f, 40.7f), new ColorRgba(240, 120, 60, 255), ready, scale: 0.88f));

    private static int Brightest(IReadOnlyList<VertexColor> drawn) => drawn.Max(v => (int)(v.Color & 0xFF));

    private static string[] Rows(SkillAnimationArchetype kind) => SkillIconPixels.Rows(kind).ToArray();
}
