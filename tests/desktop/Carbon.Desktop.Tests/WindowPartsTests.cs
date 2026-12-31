// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The rules the shared window parts keep: scroll ends, row hits, the held key, field letters and crisp edges.</summary>
public sealed class WindowPartsTests
{
    [Fact]
    public void ScrollRange_StopsAtBothEnds_AndShowsLaterRowsOneByOne()
    {
        ScrollRange range = new();
        range.Resize(total: 10, visible: 4);

        range.Step(-1).Should().BeFalse();
        range.First.Should().Be(0);
        range.Step(1).Should().BeTrue();
        range.First.Should().Be(1);
        range.Step(100).Should().BeTrue();
        range.First.Should().Be(6);
        range.Step(1).Should().BeFalse();

        range.Resize(total: 3, visible: 4);
        range.First.Should().Be(0);
        range.IsScrollable.Should().BeFalse();
    }

    [Fact]
    public void RowList_PointUnderTheLastDrawnRow_HitsNothing()
    {
        ScrollRange range = new();
        range.Resize(total: 2, visible: 4);
        UiRowList list = new(new RectangleF(0f, 0f, 100f, 184f), 44f, 46f, range);

        list.TryHit(new Vector2(10f, 47f), out int second).Should().BeTrue();
        second.Should().Be(1);
        list.TryHit(new Vector2(10f, 45f), out _).Should().BeFalse("the gap between rows belongs to neither");
        list.TryHit(new Vector2(10f, 93f), out _).Should().BeFalse("no third row is drawn");
    }

    [Fact]
    public void ScrollBar_DraggedThumb_KeepsTheGrabbedPointUnderThePointer()
    {
        ScrollRange range = new();
        range.Resize(total: 20, visible: 5);
        RectangleF track = new(100f, 0f, UiScrollBar.Width, 200f);
        UiScrollBar bar = new();
        RectangleF thumb = UiScrollBar.ThumbRect(in track, range);
        Vector2 grabbed = new(103f, thumb.Y + 7f);

        bar.HandlePointer(in track, range, grabbed, pressed: true, down: true).Should().BeTrue();
        bar.HandlePointer(in track, range, grabbed, pressed: false, down: true);
        range.First.Should().Be(0, "holding still moves nothing");
        bar.HandlePointer(in track, range, grabbed + new Vector2(0f, 500f), pressed: false, down: true);
        range.First.Should().Be(15);
        bar.HandlePointer(in track, range, grabbed, pressed: false, down: false).Should().BeFalse();
        bar.IsDragging.Should().BeFalse();
    }

    [Fact]
    public void ScrollBar_PressElsewhereAfterAnUnseenRelease_EndsTheDrag()
    {
        ScrollRange range = new();
        range.Resize(total: 20, visible: 5);
        RectangleF track = new(100f, 0f, UiScrollBar.Width, 200f);
        UiScrollBar bar = new();
        bar.HandlePointer(in track, range, new Vector2(103f, 7f), pressed: true, down: true);

        // The window closed with the button held, so no frame saw it up.
        bar.HandlePointer(in track, range, new Vector2(10f, 150f), pressed: true, down: true).Should().BeFalse();
        bar.HandlePointer(in track, range, new Vector2(10f, 190f), pressed: false, down: true).Should().BeFalse();

        range.First.Should().Be(0);
    }

    [Fact]
    public void KeyRepeat_StartsAfter360Ms_AndThenEvery55Ms()
    {
        KeyRepeat repeat = new();
        repeat.Step(pressed: true, down: true, 0.016f).Should().BeFalse();

        repeat.Step(pressed: false, down: true, 0.3f).Should().BeFalse();
        repeat.Step(pressed: false, down: true, 0.07f).Should().BeTrue();
        repeat.Step(pressed: false, down: true, 0.02f).Should().BeFalse();
        repeat.Step(pressed: false, down: true, 0.04f).Should().BeTrue();
        repeat.Step(pressed: false, down: false, 1f).Should().BeFalse();
        repeat.Step(pressed: false, down: true, 0.1f).Should().BeFalse("letting go starts the wait again");
    }

    [Fact]
    public void TextField_TellsOfTypingOnly_AndKeepsItsLetters()
    {
        TextFieldBuffer field = new(4, TextLetters.Digits) { IsFocused = true };
        int typed = 0;
        field.Typed += () => typed++;

        field.SetText("12");
        field.Clear();
        typed.Should().Be(0, "a window that fills a field has not been typed in");

        field.AppendChar('a').Should().BeFalse();
        field.AppendChar('7').Should().BeTrue();
        field.Backspace().Should().BeTrue();
        typed.Should().Be(2);
    }

    [Theory]
    [InlineData(0xD83D, 0xDE00)]
    [InlineData(0xD83D, 0)]
    [InlineData(0xDE00, 0)]
    public void TextField_TakesNoHalfOfASurrogatePair_TypedOrSet(int first, int second)
    {
        // Lone halves cannot stand in an attribute's string, so the line is built here.
        string letters = "a" + (char)first + (second == 0 ? string.Empty : ((char)second).ToString()) + "b";
        TextFieldBuffer typed = new(8) { IsFocused = true };
        TextFieldBuffer set = new(8);

        foreach (char ch in letters)
        {
            typed.AppendChar(ch).Should().Be(!char.IsSurrogate(ch));
        }

        set.SetText(letters);

        typed.Text.Should().Be("ab");
        set.Text.Should().Be("ab");
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(1.25f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    public void Edge_IsTheSameWholePixels_InEveryBagCell(float pixelScale)
    {
        foreach (float units in (float[])[1f, 2f, 3f])
        {
            float expected = UiPixelGrid.EdgePixels(units, pixelScale);
            for (int i = 0; i < 9; i++)
            {
                RectangleF cell = new(368.3f + (i * 60f), 347.7f, 56f, 56f);
                RectangleF line = UiPixelGrid.EdgeRect(in cell, UiSide.Bottom, units, pixelScale);

                (line.Height * pixelScale).Should().BeApproximately(expected, 0.001f);
                float top = line.Y * pixelScale;
                top.Should().BeApproximately(System.MathF.Round(top), 0.001f);
            }
        }
    }
}
