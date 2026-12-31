// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The character and skill windows on the shared frame (docs/art/hud-ui.md).</summary>
public sealed class CharacterSkillNightGlassTests
{
    private const int Width = 1280;
    private const int Height = 720;

    [Fact]
    public void CloseCross_IsHitWhereTheFrameDrawsIt()
    {
        PlayerModalLayout sheet = PlayerModalTabs.ComputeCompactLayout(Width, Height);
        PlayerModalLayout skills = PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        Vector2 sheetCorner = Corner(Close(in sheet));
        Vector2 skillsCorner = Corner(Close(in skills));

        CharacterSheetModalWidget.TryHitTestCloseButton(sheetCorner, Width, Height).Should().BeTrue();
        ClassSkillsModalWidget.TryHitTestCloseButton(skillsCorner, Width, Height).Should().BeTrue();
        SkillMasterModalWidget.TryHitTestCloseButton(skillsCorner, Width, Height).Should().BeTrue();
    }

    [Fact]
    public void BackToBagButton_DoesNotCoverTheCloseCross()
    {
        PlayerModalLayout sheet = PlayerModalTabs.ComputeCompactLayout(Width, Height);
        PlayerModalLayout skills = PlayerModalTabs.ComputeSkillsLayout(Width, Height);

        PlayerModalTabs.GetBackToInventoryButtonRect(in sheet).Right.Should().BeLessThanOrEqualTo(Close(in sheet).X);
        PlayerModalTabs.GetBackToInventoryButtonRect(in skills).Right.Should().BeLessThanOrEqualTo(Close(in skills).X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SkillWindows_TheWallThePageAndTheStripStandApart(bool strip)
    {
        SkillWindowLayout layout = SkillWindowLayout.For(Width, Height, strip);
        RectangleF wall = layout.Wall;
        RectangleF page = layout.Page;

        wall.Right.Should().BeLessThan(page.X);
        layout.SkillCell(passive: false, 9).Bottom.Should().BeLessThanOrEqualTo(layout.SectionTitle(passive: true).Y);
        layout.SkillCell(passive: true, 5).Bottom.Should().BeLessThanOrEqualTo(wall.Bottom);
        layout.SkillCell(passive: false, 4).Right.Should().BeLessThanOrEqualTo(wall.Right);
        layout.Need(3).Bottom.Should().BeLessThanOrEqualTo(strip ? page.Bottom : layout.TrainButton.Y);
        if (strip)
        {
            wall.Bottom.Should().BeLessThan(layout.Strip.Y);
        }
    }

    private static RectangleF Close(in PlayerModalLayout layout) =>
        UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), layout.Scale);

    // A point just inside the frame's cross, outside the smaller buttons the windows drew before.
    private static Vector2 Corner(RectangleF r) => new(r.X + 1f, r.Y + 1f);
}
