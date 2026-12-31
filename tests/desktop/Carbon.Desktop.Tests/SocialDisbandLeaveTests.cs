// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Graphics.Batching.Common;
using Carbon.Social.Guilds;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Disbanding and leaving a guild ask first, and only the dialog's own button says yes.</summary>
public sealed class SocialDisbandLeaveTests
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly ISocialSession _social = Substitute.For<ISocialSession>();
    private readonly SocialModalState _state = new(static () => { });
    private readonly ChatPanelState _chat = new();
    private readonly SocialModalWidget _widget;

    public SocialDisbandLeaveTests() => _widget = new SocialModalWidget(_state);

    [Theory]
    [InlineData(GuildRank.Leader, 2, SocialConfirmKind.DisbandGuild, true)]
    [InlineData(GuildRank.Leader, 1, SocialConfirmKind.LeaveGuild, false)]
    [InlineData(GuildRank.Member, 2, SocialConfirmKind.LeaveGuild, false)]
    public void LastButton_AsksAndSendsOnlyAfterTheDialogButton(GuildRank rank, int members, SocialConfirmKind kind, bool disbands)
    {
        this.PressTheLastButton(rank, members);
        _state.ConfirmKind.Should().Be(kind);

        _widget.HandleEnterPressed(_social, 0L).Should().BeTrue();
        _social.MembershipRequests.ReceivedCalls().Should().BeEmpty();
        _state.HasConfirmDialog.Should().BeTrue("Enter does not answer a question that destroys");

        this.Click(Middle(_widget.Dialog.Layout(Width, Height).Confirm));
        _ = _social.MembershipRequests.Received(disbands ? 1 : 0).TryDisband();
        _ = _social.MembershipRequests.Received(disbands ? 0 : 1).TryLeave();
        _state.HasConfirmDialog.Should().BeFalse();
    }

    [Fact]
    public void Cancel_SendsNothing()
    {
        this.PressTheLastButton(GuildRank.Leader, 2);

        this.Click(Middle(_widget.Dialog.Layout(Width, Height).Cancel));

        _state.HasConfirmDialog.Should().BeFalse();
        _social.MembershipRequests.ReceivedCalls().Should().BeEmpty();
    }

    private static Vector2 Middle(in RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private void Click(Vector2 at) => _ = _widget.HandleClick(_social, _chat, at, Width, Height);

    private void PressTheLastButton(GuildRank rank, int members)
    {
        GuildMemberEntry[] roster = new GuildMemberEntry[members];
        for (int i = 0; i < members; i++)
        {
            roster[i] = new GuildMemberEntry(i == 0 ? "Me" : $"Other{i}", i == 0 ? rank : GuildRank.Member, Online: true);
        }

        _social.Snapshot.Returns(SocialSnapshot.Empty with { GuildName = "Knights", GuildTag = "KN", MyRank = rank, Members = roster });
        _state.OnOpened(SocialTab.Guild);
        _widget.Update(_social, new ChatPanelState(), "Me", 0f);
        RectangleF content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(Width, Height));
        this.Click(Middle(GuildLayout.For(in content, GuildPermissions.CanInvite(rank)).Leave));
    }
}
