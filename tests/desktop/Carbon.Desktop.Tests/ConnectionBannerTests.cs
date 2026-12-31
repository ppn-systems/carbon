// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Elements.Notices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The server link banner: hidden while online, and a persistent line with the time down otherwise.</summary>
public sealed class ConnectionBannerTests
{
    [Theory]
    [InlineData(SessionLinkState.Reconnecting, "net.banner.reconnecting")]
    [InlineData(SessionLinkState.Offline, "net.banner.offline")]
    [InlineData(SessionLinkState.SignedOut, "net.banner.signed_out")]
    public void TextKey_LinkDown_NamesTheStateLine(SessionLinkState state, string key) =>
        ConnectionBannerWidget.TextKey(state).Should().Be(key);

    [Fact]
    public void TextKey_Online_HasNoLine() =>
        ConnectionBannerWidget.TextKey(SessionLinkState.Online).Should().BeNull("the banner hides while the link is up");

    [Fact]
    public void Update_WhileDown_CountsSecondsAndShowsThemInTheLine()
    {
        ConnectionBannerWidget banner = new();
        banner.Update(SessionLinkState.Online, 1f);
        banner.IsVisible.Should().BeFalse();

        for (int i = 0; i < 25; i++)
        {
            banner.Update(SessionLinkState.Reconnecting, 0.5f);
        }

        banner.IsVisible.Should().BeTrue();
        banner.DownSeconds.Should().Be(12, "25 half-second frames went by since the link dropped");
        banner.Text.Should().Contain("12");
    }

    [Fact]
    public void Update_LinkBack_HidesAndResetsTheTimer()
    {
        ConnectionBannerWidget banner = new();
        banner.Update(SessionLinkState.Offline, 30f);
        banner.Update(SessionLinkState.Online, 0.016f);
        banner.IsVisible.Should().BeFalse();
        banner.Update(SessionLinkState.Offline, 0.5f);
        banner.DownSeconds.Should().Be(0, "a new outage starts its own count");
    }

    [Fact]
    public void ConnectionBanner_DrawList_IsSeparateFromTheMainHud_SoModalsDoNotHideIt()
    {
        HudLists.Of(c => c.ConnectionBanner).Should().Equal([typeof(ConnectionBannerElement)]);
        HudLists.Of(c => c.MainHud).Should().NotContain(typeof(ConnectionBannerElement), "the main HUD hides while a modal is open");
    }
}
