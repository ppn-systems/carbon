// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Chat.Messages;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The entries of the menu on a name.</summary>
public sealed class ChatNameMenuTests
{
    [Theory]
    [InlineData(false, "chat.menu.whisper,chat.menu.block,player_trade.icon.trade,social.menu.add_friend,party.icon,chat.menu.report")]
    [InlineData(true, "chat.menu.whisper,chat.menu.block,player_trade.icon.trade,social.menu.add_friend,party.icon,social.menu.invite,chat.menu.report")]
    public void Entries_InviteToTheGuildOnlyForWhoMay(bool officer, string keys)
    {
        ChatNameMenu menu = new(() => officer);

        string.Join(',', System.Linq.Enumerable.Select(menu.Entries, static e => e.TextKey)).Should().Be(keys);
        System.Linq.Enumerable.Where(menu.Entries, static e => e.IsDangerous).Should().HaveCount(2);
    }

    [Fact]
    public void Close_ForgetsWhomItWasAbout()
    {
        ChatNameMenu menu = new(static () => false);
        menu.Open("Ann", new System.Numerics.Vector2(1f, 2f), 7UL);
        menu.IsOpen.Should().BeTrue();

        menu.Close();

        menu.IsOpen.Should().BeFalse();
        menu.Name.Should().BeEmpty();
    }
}
