// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The Social window on the night-glass parts (docs/art/hud-ui.md).</summary>
public sealed class SocialNightGlassTests
{
    private const int Width = 1280;
    private const int Height = 720;
    private static readonly RectangleF s_row = new(10f, 10f, 200f, 40f);

    [Fact]
    public void CloseButton_AtTheSharedFramePlace_IsHitWhereItIsDrawn()
    {
        RectangleF window = SocialModalLayout.WindowRect(Width, Height);
        RectangleF close = UiWindowFrame.CloseRect(in window);

        SocialModalLayout.CloseRect(in window).Should().Be(close);
        SocialModalLayout.TryHitTestClose(new Vector2(close.X + 1f, close.Y + 1f), Width, Height).Should().BeTrue();
    }

    [Fact]
    public void OnlineFilter_OnTheReferenceCanvas_HasRoomForItsVietnameseLabel()
    {
        RectangleF content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(Width, Height));

        SocialFilterBar filter = FriendsLayout.For(in content).Filter;

        filter.Online.Width.Should().BeGreaterThanOrEqualTo(72f);
        filter.Search.Right.Should().BeLessThanOrEqualTo(filter.All.X, "the filters do not cover the search box");
    }

    [Fact]
    public void CutRowText_UnderTheCursor_IsOfferedAsATooltip()
    {
        SocialPointer pointer = new() { Mouse = new Vector2(20f, 20f) };

        pointer.OfferCutText("fits", textWidth: 40f, maxWidth: 100f, in s_row);
        pointer.Tooltip.Should().BeNull();

        pointer.OfferCutText("a name that was cut", textWidth: 140f, maxWidth: 100f, in s_row);
        pointer.Tooltip.Should().Be("a name that was cut");

        pointer.ClearTooltip();
        pointer.Mouse = null;
        pointer.OfferCutText("a name that was cut", textWidth: 140f, maxWidth: 100f, in s_row);
        pointer.Tooltip.Should().BeNull();
    }

    [Fact]
    public void GuildFee_TheBalanceCannotPay_IsReportedAsLacking()
    {
        SocialGuildCreatePage.CanAffordFee(balance: 99L, fee: 100U).Should().BeFalse();
        SocialGuildCreatePage.CanAffordFee(balance: 100L, fee: 100U).Should().BeTrue();
        SocialGuildCreatePage.CanAffordFee(balance: 0L, fee: 0U).Should().BeTrue();
    }
}
