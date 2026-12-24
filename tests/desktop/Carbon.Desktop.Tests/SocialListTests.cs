// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The scrolling lists of the social window: the wheel moves them, and only a drawn row can be pressed.</summary>
public sealed class SocialListTests
{
    private const int Count = 30;

    private readonly ISocialSession _social = Substitute.For<ISocialSession>();
    private readonly SocialModalState _state = new();
    private readonly RectangleF _content;
    private readonly RectangleF _list;

    public SocialListTests()
    {
        string[] names = [.. Enumerable.Range(0, Count).Select(i => $"player{i}")];
        _social.Snapshot.Returns(SocialSnapshot.Empty with { BlockedPlayers = names });
        _content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(1280, 720), 1f);
        SocialBlockedTab.ComputeRects(_content, 1f, out _, out _list, out _);
    }

    [Fact]
    public void Wheel_DownMovesTheListDown_AndUpMovesItBack()
    {
        SocialBlockedTab tab = new();
        Vector2 inside = new(_list.X + 5f, _list.Y + 5f);

        tab.HandleScroll(_social, _state, _content, 1f, inside, delta: 1);
        _state.ScrollRows.Should().Be(1);

        tab.HandleScroll(_social, _state, _content, 1f, inside, delta: -1);
        _state.ScrollRows.Should().Be(0);
    }

    [Fact]
    public void Click_UnderTheLastDrawnRow_PressesNothing()
    {
        SocialBlockedTab tab = new();
        IChatSession chat = Substitute.For<IChatSession>();
        float rowHeight = SocialModalLayout.RowHeight;
        int drawn = (int)(_list.Height / rowHeight);
        (_list.Height - (drawn * rowHeight)).Should().BeGreaterThan(9f, "the strip must be tall enough to hold the top of a button");

        // Sweep the strip across the width: the next row's Unblock button would sit at its right end.
        for (float x = _list.X; x < _list.Right; x += 4f)
        {
            tab.HandleClick(_social, chat, _state, _content, 1f, new Vector2(x, _list.Y + (drawn * rowHeight) + 9f));
        }

        chat.DidNotReceiveWithAnyArgs().TrySetBlocked(default!, default);
    }

    [Theory]
    [InlineData(-1f, -1)]
    [InlineData(0f, 4)]
    [InlineData(125f, 6)]
    [InlineData(126f, -1)]
    public void RowAt_AcceptsOnlyTheDrawnRows(float below, int expected) =>
        SocialModalLayout.RowAt(100f + below, listTop: 100f, rowHeight: 42f, offset: 4, visibleRows: 3, count: 20).Should().Be(expected);
}
