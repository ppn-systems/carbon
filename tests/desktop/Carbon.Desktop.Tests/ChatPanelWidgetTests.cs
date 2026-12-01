// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Rendering.Hud.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Chat panel rows and commands (ADR-058).</summary>
[Collection("GameText")]
public sealed class ChatPanelWidgetTests
{
    private const float CharWidth = 7f;

    private static readonly ChatTextMeasure s_mono = static text => text.Length * CharWidth;

    [Fact]
    public void EnsureRows_LongLine_WrapsInsideTheLogWidth_AndKeepsTheClickableName()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        state.Add(new ChatLine { Channel = ChatChannel.World, SenderId = 7UL, SenderName = "Ann", Text = string.Join(' ', Enumerable.Repeat("chatter", 30)) });

        widget.EnsureRows(s_mono, 40 * CharWidth);

        widget.Rows.Count.Should().BeGreaterThan(3);
        widget.Rows.Should().OnlyContain(r => r.Length * CharWidth <= 40 * CharWidth);
        ChatRow first = widget.Rows[0];
        first.HasName.Should().BeTrue();
        first.Display.Substring(first.NameStart, first.NameLength).Should().Be("Ann");
        widget.Rows.Skip(1).Should().OnlyContain(r => !r.HasName);
    }

    [Fact]
    public void EnsureRows_ShowsOnlyTheTabsChannel_AndAddsButtonsUnderAnOpenOffer()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        state.Add(new ChatLine { Channel = ChatChannel.World, SenderName = "Ann", Text = "hello" });
        ChatLine offer = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.TradeInvite, Args = ["Bob"], NoticeId = 5U };
        state.Add(offer);

        widget.EnsureRows(s_mono, 300f);
        widget.Rows.Should().HaveCount(3);
        widget.Rows[2].IsOfferButtons.Should().BeTrue();

        state.SelectTab(ChatTab.World);
        widget.EnsureRows(s_mono, 300f);
        widget.Rows.Should().ContainSingle().Which.Line.Channel.Should().Be(ChatChannel.World);

        state.SelectTab(ChatTab.System);
        offer.IsAnswered = true;
        state.InvalidateRows();
        widget.EnsureRows(s_mono, 300f);
        widget.Rows.Should().ContainSingle("the buttons go once the offer is answered");
    }

    [Fact]
    public void Submit_RoutesCommandsToTheSession()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();

        Type(state, "/w Bob hi there");
        widget.Submit(session);
        Type(state, "again");
        widget.Submit(session);
        Type(state, "/block Spammer");
        widget.Submit(session);
        Type(state, "/world");
        widget.Submit(session);

        session.Sent.Should().Equal((ChatChannel.Whisper, "Bob", "hi there"), (ChatChannel.Whisper, "Bob", "again"));
        session.Blocks.Should().Equal(("Spammer", true));
        state.InputChannel.Should().Be(ChatChannel.World);
        state.IsTyping.Should().BeTrue("a bare channel switch keeps the input line open");
    }

    [Fact]
    public void Submit_UnknownCommand_AddsALocalRefusalLine()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();

        Type(state, "/dance");
        widget.Submit(session);

        session.Sent.Should().BeEmpty();
        state.Log.Count.Should().Be(1);
        state.Log[0].NoticeKind.Should().Be(SystemNoticeKind.MessageRejected);
        state.IsTyping.Should().BeFalse();
    }

    private static void Type(ChatPanelState state, string text)
    {
        state.BeginTyping();
        foreach (char c in text)
        {
            _ = state.AppendChar(c);
        }
    }

    private sealed class RecordingChatSession : IChatSession
    {
        public List<(ChatChannel Channel, string Target, string Text)> Sent { get; } = [];

        public List<(string Name, bool Block)> Blocks { get; } = [];

        public bool TrySend(ChatChannel channel, string targetName, string text)
        {
            this.Sent.Add((channel, targetName, text));
            return true;
        }

        public bool TrySetBlocked(string targetName, bool block)
        {
            this.Blocks.Add((targetName, block));
            return true;
        }

        public bool TryAnswer(uint noticeId, bool accept) => true;

        public void DrainIncoming(List<ChatLine> output)
        {
        }
    }
}
