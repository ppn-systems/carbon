// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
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
    public void Submit_ServerSlashCommand_SendsCommandPacket_WhileInvalidClientSyntaxRefusesLocally()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();

        Type(state, "/dance");
        widget.Submit(session);

        session.Sent.Should().BeEmpty();
        session.SentCommands.Should().Equal("/dance");
        state.IsTyping.Should().BeFalse();

        Type(state, "/w");
        widget.Submit(session);

        state.Log.Count.Should().Be(1);
        state.Log[0].NoticeKind.Should().Be(SystemNoticeKind.MessageRejected);
        state.History.Count.Should().Be(2);
    }

    [Fact]
    public void Submit_WorldLineThePlayerCannotPay_IsNotSent_KeepsTheText_AndFlashesTheFee()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new() { WorldFeeDiamonds = 2 };
        widget.Update(session, 0f, null, 1280, 720);

        Type(state, "/world selling ore");
        widget.Submit(session, diamonds: 1);

        session.Sent.Should().BeEmpty();
        state.IsTyping.Should().BeTrue();
        state.Input.Should().Be("/world selling ore");
        state.FeeRefusalSeconds.Should().BeGreaterThan(0f);
        state.ShowsWorldFee.Should().BeTrue("the badge shows while typing on World");

        widget.Submit(session, diamonds: 2);
        session.Sent.Should().Equal((ChatChannel.World, string.Empty, "selling ore"));
    }

    [Fact]
    public void InsufficientDiamondsNotice_FlashesTheFee_InsteadOfAddingALine()
    {
        ChatPanelState state = new();

        state.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.InsufficientDiamonds, Args = ["1"] });

        state.Log.Count.Should().Be(0);
        state.FeeRefusalSeconds.Should().Be(ChatPanelState.FeeRefusalFlashSeconds);
        state.Step(ChatPanelState.FeeRefusalFlashSeconds, hovered: false);
        state.FeeRefusalSeconds.Should().Be(0f);
    }

    [Fact]
    public void ShowsWorldFee_OnlyForTheWorldChannelWithAFee()
    {
        ChatPanelState state = new() { WorldFee = 1 };
        state.ShowsWorldFee.Should().BeFalse("Nearby is the default channel");
        state.SelectTab(ChatTab.World);
        state.ShowsWorldFee.Should().BeTrue();
        state.WorldFee = 0;
        state.ShowsWorldFee.Should().BeFalse();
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
        public int WorldFeeDiamonds { get; set; }

        public List<(ChatChannel Channel, string Target, string Text)> Sent { get; } = [];

        public List<string> SentCommands { get; } = [];

        public List<(string Name, bool Block)> Blocks { get; } = [];

        public bool TrySendCommand(string rawCommand)
        {
            this.SentCommands.Add(rawCommand);
            return true;
        }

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
