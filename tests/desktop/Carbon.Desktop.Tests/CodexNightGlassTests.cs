// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Ui.Skin;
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

        layout.CloseButton.Should().Be(UiWindowFrame.CloseRect(in window, layout.Scale));
    }

    [Fact]
    public void Layout_IngredientNames_HaveRoomUnderTheirIconsInsideThePane()
    {
        CodexModalLayout layout = CodexModalLayout.Compute(1280, 720);

        for (int i = 0; i < 5; i++)
        {
            RectangleF icon = layout.GetIngredientRect(i);
            RectangleF name = layout.GetIngredientNameRect(i);

            name.Width.Should().BeGreaterThanOrEqualTo(88f);
            name.Y.Should().BeGreaterThanOrEqualTo(icon.Bottom);
            name.Right.Should().BeLessThanOrEqualTo(layout.RightPane.Right);
            name.Bottom.Should().BeLessThanOrEqualTo(layout.RightPane.Bottom);
            if (i > 0)
            {
                name.X.Should().BeGreaterThanOrEqualTo(layout.GetIngredientNameRect(i - 1).Right);
            }
        }
    }
}
