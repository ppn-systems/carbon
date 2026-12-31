// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>With reduced motion the tab line and the dialog only fade; nothing on them moves.</summary>
public sealed class ReducedMotionPartsTests
{
    [Fact]
    public void TabLine_GoesToTheNewTabAtOnce()
    {
        UiTabStrip strip = new();
        _ = strip.LineX(0f, time: 0f, reduceMotion: true);

        strip.LineX(200f, time: 0.001f, reduceMotion: true).Should().Be(200f);
    }

    [Fact]
    public void TabLine_SlidesOtherwise()
    {
        UiTabStrip strip = new();
        _ = strip.LineX(0f, time: 0f, reduceMotion: false);

        strip.LineX(200f, time: 0.001f, reduceMotion: false).Should().BeLessThan(200f);
    }

    [Fact]
    public void Dialog_KeepsItsPlaceAndOnlyFades()
    {
        UiDialogContent content = new("Title", "Subject", UiPalette.TextPrimary, "Body", "Yes", "No", UiButtonKind.Primary);
        UiConfirmDialog dialog = new();
        dialog.Update(true, in content, time: 0f, reduceMotion: true);
        RectangleF box = dialog.Layout(1280, 720).Box;
        float first = dialog.Alpha;

        dialog.Update(true, in content, time: 0.05f, reduceMotion: true);

        dialog.Layout(1280, 720).Box.Should().Be(box);
        dialog.Alpha.Should().BeGreaterThan(first);
    }
}
