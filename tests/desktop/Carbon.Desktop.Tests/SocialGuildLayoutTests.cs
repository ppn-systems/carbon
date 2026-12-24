// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The guild window's member card: its buttons leave the member's lines readable.</summary>
public sealed class SocialGuildLayoutTests
{
    // Where the card's two text lines end: name and presence, then rank and class.
    private const float MemberLines = 46f;

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void PartyInviteButton_SitsUnderTheMemberLines(int width, int height)
    {
        RectangleF window = SocialModalLayout.WindowRect(width, height);
        float scale = SocialModalLayout.Scale(width, height);
        RectangleF content = SocialModalLayout.ContentRect(window, scale);
        SocialGuildTab.ComputeRects(
            content, scale, out _, out _, out _, out _, out _, out _, out _, out _, out _, out _, out _,
            out RectangleF detailCard, out _, out _, out _, out _);
        SocialGuildTab.ComputeMemberButtons(detailCard, scale, true, true, false, true, true, out RectangleF whisper, out _, out _, out _);

        RectangleF party = SocialSkinPrimitives.PartyButtonRect(detailCard, whisper, scale);

        party.Y.Should().BeGreaterThanOrEqualTo(detailCard.Y + (MemberLines * scale));
        party.Bottom.Should().BeLessThanOrEqualTo(whisper.Y);
    }
}
