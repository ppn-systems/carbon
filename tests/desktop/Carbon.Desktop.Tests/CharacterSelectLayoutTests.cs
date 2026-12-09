// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Ui.Menu.Forms.Character;

namespace Carbon.Desktop.Tests;

/// <summary>The hero roster and creator geometry, pinned to the values the scene used to lay out inline.</summary>
public sealed class CharacterSelectLayoutTests
{
    private static readonly Vector2 s_origin = CharacterSelectLayout.GetOrigin(1280, 720);

    [Fact]
    public void GetOrigin_1280x720_CentresThePanelTenUnitsLow() =>
        s_origin.Should().Be(new Vector2(180f, 80f));

    [Fact]
    public void GetOrigin_OddCanvas_FloorsToWholeUnits() =>
        CharacterSelectLayout.GetOrigin(1365, 767).Should().Be(new Vector2(222f, 103f));

    [Fact]
    public void Cards_1280x720_MatchTheInlineLayout()
    {
        CharacterSelectLayout.GetPanelRect(s_origin).Should().Be(new RectangleF(180f, 80f, 920f, 580f));
        CharacterSelectLayout.GetStageCardRect(s_origin).Should().Be(new RectangleF(488f, 148f, 268f, 452f));
        CharacterSelectLayout.GetRightCardRect(s_origin).Should().Be(new RectangleF(772f, 148f, 306f, 452f));
        CharacterSelectLayout.GetStatusRect(s_origin).Should().Be(new RectangleF(202f, 614f, 876f, 30f));
        CharacterSelectLayout.GetHeaderPosition(s_origin).Should().Be(new Vector2(202f, 98f));
    }

    [Fact]
    public void Buttons_1280x720_MatchTheInlineLayout()
    {
        CharacterSelectLayout.GetBackButtonRect(s_origin).Should().Be(new RectangleF(978f, 94f, 100f, 34f));
        CharacterSelectLayout.GetNewCharacterButtonRect(s_origin).Should().Be(new RectangleF(202f, 556f, 270f, 44f));
        CharacterSelectLayout.GetEnterWorldButtonRect(s_origin).Should().Be(new RectangleF(788f, 540f, 274f, 46f));
        CharacterSelectLayout.GetTurnButtonRect(s_origin, right: false).Should().Be(new RectangleF(504f, 552f, 112f, 32f));
        CharacterSelectLayout.GetTurnButtonRect(s_origin, right: true).Should().Be(new RectangleF(628f, 552f, 112f, 32f));
    }

    [Theory]
    [InlineData(0, 148f)]
    [InlineData(3, 400f)]
    public void Slots_1280x720_StackEvery84Units(int index, float top)
    {
        RectangleF slot = CharacterSelectLayout.GetSlotRect(s_origin, index);

        slot.Should().Be(new RectangleF(202f, top, 270f, 76f));
        CharacterSelectLayout.GetSlotPortraitRect(in slot).Should().Be(new RectangleF(212f, top + 12f, 52f, 52f));
        CharacterSelectLayout.GetSlotPortraitCenter(in slot).Should().Be(new Vector2(238f, top + 38f));
    }
}
