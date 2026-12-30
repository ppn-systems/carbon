// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Codex.Compendium;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class CodexNightGlassTests
{
    [Fact]
    public void Layout_CloseButton_IsTheSharedFrameCross()
    {
        CodexModalLayout layout = CodexModalLayout.Compute(1280, 720);
        RectangleF window = layout.Window;

        layout.CloseButton.Should().Be(UiWindowFrame.CloseRect(in window));
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(960, 540)]
    public void Layout_CardAndItsUses_StayInsideTheRightPane(int width, int height)
    {
        CodexModalLayout modal = CodexModalLayout.Compute(width, height);
        CodexCompendiumLayout layout = new(modal);

        layout.CardArea.X.Should().BeGreaterThanOrEqualTo(modal.RightPane.X);
        layout.UsesColumn.X.Should().BeGreaterThanOrEqualTo(layout.CardArea.Right);
        layout.UsesColumn.Right.Should().BeLessThanOrEqualTo(modal.RightPane.Right);
        layout.UsesColumn.Width.Should().BeGreaterThanOrEqualTo(120f, "a name needs room beside its icon");
    }
}
