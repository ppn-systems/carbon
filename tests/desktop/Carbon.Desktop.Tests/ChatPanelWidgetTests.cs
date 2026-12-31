// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Graphics.Windowing.Input;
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
        state.Offers.Close(offer);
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
        widget.Submit(session, diamonds: 100);
        Type(state, "again");
        widget.Submit(session, diamonds: 100);
        Type(state, "/block Spammer");
        widget.Submit(session, diamonds: 100);
        Type(state, "/world");
        widget.Submit(session, diamonds: 100);

        session.Sent.Should().Equal((ChatChannel.Whisper, "Bob", "hi there"), (ChatChannel.Whisper, "Bob", "again"));
        session.Blocks.Should().Equal(("Spammer", true));
        state.Address.Channel.Should().Be(ChatChannel.World);
        state.InputLine.IsTyping.Should().BeTrue("a bare channel switch keeps the input line open");
    }

    [Fact]
    public void Submit_ServerSlashCommand_SendsCommandPacket_WhileInvalidClientSyntaxRefusesLocally()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();

        Type(state, "/dance");
        widget.Submit(session, diamonds: 100);

        session.Sent.Should().BeEmpty();
        session.SentCommands.Should().Equal("/dance");
        state.InputLine.IsTyping.Should().BeFalse();

        Type(state, "/w");
        widget.Submit(session, diamonds: 100);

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
        widget.Update(session, 0f, null, 1280, 720, world: null, social: null);

        Type(state, "/world selling ore");
        widget.Submit(session, diamonds: 1);

        session.Sent.Should().BeEmpty();
        state.InputLine.IsTyping.Should().BeTrue();
        state.Draft.Text.Should().Be("/world selling ore");
        state.Fee.RefusalSeconds.Should().BeGreaterThan(0f);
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
        state.Fee.RefusalSeconds.Should().Be(ChatWorldFee.FlashSeconds);
        state.Step(ChatWorldFee.FlashSeconds, hovered: false);
        state.Fee.RefusalSeconds.Should().Be(0f);
    }

    [Fact]
    public void ShowsWorldFee_OnlyForTheWorldChannelWithAFee()
    {
        ChatPanelState state = new() { Fee = { Diamonds = 1 } };
        state.ShowsWorldFee.Should().BeFalse("Nearby is the default channel");
        state.SelectTab(ChatTab.World);
        state.ShowsWorldFee.Should().BeTrue();
        state.Fee.Diamonds = 0;
        state.ShowsWorldFee.Should().BeFalse();
    }

    [Fact]
    public void WhisperTab_WithNobodyToAnswer_NeverSendsThePlainLine_AndKeepsIt()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();
        state.SelectTab(ChatTab.World);
        state.SelectTab(ChatTab.Whisper);

        TypeOnTab(state, "my secret");
        widget.Submit(session, diamonds: 100);

        session.Sent.Should().BeEmpty();
        state.InputLine.IsTyping.Should().BeTrue();
        state.Draft.Text.Should().Be("my secret");
        widget.GetInputChannelLabel().Should().Be(GameText.Get("chat.channel.whisper_none"));
    }

    [Fact]
    public void WhisperTab_PlainLines_StayPrivateAfterEveryWayOfOpeningTheInput()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();
        state.Add(Whisper("Ann", outgoing: false));
        state.SelectTab(ChatTab.Whisper);

        // A one-off public command is the player's explicit choice; the next plain line is private again.
        TypeOnTab(state, "/n hello");
        widget.Submit(session, diamonds: 100);
        TypeOnTab(state, "one");
        widget.Submit(session, diamonds: 100);
        TypeOnTab(state, "/world hello");
        widget.Submit(session, diamonds: 100);
        state.BeginCommandTyping();
        _ = state.InputLine.Press(new EditingKeyPress(EditingKey.Backspace));
        Append(state, "two");
        widget.Submit(session, diamonds: 100);

        session.Sent.Should().Equal(
            (ChatChannel.Nearby, string.Empty, "hello"),
            (ChatChannel.Whisper, "Ann", "one"),
            (ChatChannel.World, string.Empty, "hello"),
            (ChatChannel.Whisper, "Ann", "two"));
    }

    [Theory]
    [InlineData("/n", ChatTab.Nearby)]
    [InlineData("/world", ChatTab.World)]
    [InlineData("/g", ChatTab.Guild)]
    [InlineData("/p", ChatTab.All)]
    public void WhisperTab_SwitchingTheOpenInputToAnotherChannel_LeavesTheTab(string command, ChatTab expected)
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        state.SelectTab(ChatTab.Whisper);

        TypeOnTab(state, command);
        widget.Submit(new RecordingChatSession(), diamonds: 100);

        state.InputLine.IsTyping.Should().BeTrue();
        state.View.Tab.Should().Be(expected);
    }

    [Fact]
    public void WhisperTab_AnUnpaidWorldLine_LeavesTheTabWithItsText()
    {
        ChatPanelState state = new() { Fee = { Diamonds = 2 } };
        ChatPanelWidget widget = new(state);
        state.SelectTab(ChatTab.Whisper);

        TypeOnTab(state, "/world selling");
        widget.Submit(new RecordingChatSession(), diamonds: 0);

        state.View.Tab.Should().Be(ChatTab.World);
        state.Draft.Text.Should().Be("/world selling");
    }

    [Fact]
    public void WhisperTab_AnswersTheNewestPartner_AndKeepsTheTargetWhileTyping()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();
        state.Add(Whisper("Ann", outgoing: false));
        state.Add(Whisper("Bob", outgoing: true));
        state.SelectTab(ChatTab.Whisper);

        TypeOnTab(state, "for Bob");
        state.Add(Whisper("Cid", outgoing: false));
        state.SelectTab(ChatTab.Whisper);
        widget.Submit(session, diamonds: 100);
        state.Add(Whisper("Cid", outgoing: false));
        TypeOnTab(state, "for Cid");
        widget.Submit(session, diamonds: 100);

        session.Sent.Should().Equal((ChatChannel.Whisper, "Bob", "for Bob"), (ChatChannel.Whisper, "Cid", "for Cid"));
    }

    [Fact]
    public void Reply_AnswersWhoeverHadWrittenWhenTheLineOpened()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();
        state.Add(Whisper("Ann", outgoing: false));

        Type(state, "/r on my way");
        state.Add(Whisper("Cid", outgoing: false));
        widget.Submit(session, diamonds: 100);
        Type(state, "/r");
        widget.Submit(session, diamonds: 100);

        session.Sent.Should().Equal((ChatChannel.Whisper, "Ann", "on my way"));
        state.Address.Channel.Should().Be(ChatChannel.Whisper);
        state.Address.WhisperTarget.Should().Be("Cid", "Cid wrote last, and no delivered copy of the line to Ann has arrived");
    }

    [Theory]
    [InlineData(ChatTab.World)]
    [InlineData(ChatTab.Nearby)]
    [InlineData(ChatTab.Guild)]
    [InlineData(ChatTab.System)]
    [InlineData(ChatTab.All)]
    public void WhisperTab_ClickingAnotherTabWhileTyping_KeepsTheLinePrivate(ChatTab clicked)
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();
        state.Add(Whisper("Ann", outgoing: false));
        state.SelectTab(ChatTab.Whisper);

        TypeOnTab(state, "my secret");
        state.SelectTab(clicked);
        widget.Submit(session, diamonds: 100);

        session.Sent.Should().Equal((ChatChannel.Whisper, "Ann", "my secret"));
    }

    [Fact]
    public void WhisperTab_OpeningGuildChatWhileTyping_DropsTheWhisper()
    {
        ChatPanelState state = new();
        state.Add(Whisper("Ann", outgoing: false));
        state.SelectTab(ChatTab.Whisper);

        TypeOnTab(state, "my secret");
        state.BeginGuildTyping();

        state.Address.Channel.Should().Be(ChatChannel.Guild);
        state.Draft.Text.Should().BeEmpty();
    }

    [Theory]
    [InlineData("a secret")]
    [InlineData("/r a secret")]
    [InlineData("/w Ann a secret")]
    public void History_AWhisperRecalledOnAPublicTab_StillGoesToTheSamePlayer(string typed)
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();
        state.Add(Whisper("Ann", outgoing: false));
        state.SelectTab(ChatTab.Whisper);
        TypeOnTab(state, typed);
        widget.Submit(session, diamonds: 100);
        state.Add(Whisper("Cid", outgoing: false));
        state.SelectTab(ChatTab.World);

        state.BeginTyping();
        _ = state.History.TryStepPrevious(state.Draft.Text, out string recalled);
        state.InputLine.Replace(recalled);
        widget.Submit(session, diamonds: 100);

        session.Sent.Should().Equal((ChatChannel.Whisper, "Ann", "a secret"), (ChatChannel.Whisper, "Ann", "a secret"));
    }

    [Fact]
    public void NameMenu_PickingAnotherPlayerWhileTyping_DropsTheWhisper()
    {
        ChatPanelState state = new();
        state.Add(Whisper("Ann", outgoing: false));
        state.SelectTab(ChatTab.Whisper);
        TypeOnTab(state, "my secret");

        state.BeginWhisper("Ann");
        state.Draft.Text.Should().Be("my secret");
        state.BeginWhisper("Cid");

        state.Address.WhisperTarget.Should().Be("Cid");
        state.Draft.Text.Should().BeEmpty();
    }

    [Fact]
    public void WhisperTab_ClickingItAgainWithNobodyNamed_DoesNotAimTheTypedLine()
    {
        ChatPanelState state = new();
        state.SelectTab(ChatTab.Whisper);
        TypeOnTab(state, "my secret");
        state.Add(Whisper("Cid", outgoing: false));

        state.SelectTab(ChatTab.Whisper);

        state.Address.WhisperTarget.Should().BeEmpty();
    }

    [Fact]
    public void Reply_AWhisperThatWasNotDelivered_DoesNotBecomeTheTarget()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();
        state.Add(Whisper("Ann", outgoing: false));

        Type(state, "/w Nobody hi");
        widget.Submit(session, diamonds: 100);

        state.Address.ReplyTarget.Should().Be("Ann");
    }

    [Fact]
    public void Reply_WithNobodyToAnswer_SendsNothing()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        RecordingChatSession session = new();

        Type(state, "/r hello");
        widget.Submit(session, diamonds: 100);

        session.Sent.Should().BeEmpty();
        session.SentCommands.Should().BeEmpty();
        state.Log[0].NoticeKind.Should().Be(SystemNoticeKind.MessageRejected);
    }

    [Theory]
    [InlineData(ChatTab.World)]
    [InlineData(ChatTab.Nearby)]
    [InlineData(ChatTab.Whisper)]
    [InlineData(ChatTab.Guild)]
    public void EnsureRows_AChannelTab_ShowsPartyLinesAndAnswers_ButNoNews(ChatTab tab)
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        state.SelectTab(tab);
        state.Add(new ChatLine { Channel = ChatChannel.Party, SenderName = "Ann", Text = "pull" });
        state.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.PlayerNotFound, Args = ["Bob"] });
        state.Add(new ChatLine { Channel = ChatChannel.System, CommandFeedbackCode = CommandFeedbackCode.UnknownCommand, Args = ["x"] });
        state.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.Announcement, Args = ["restart"] });

        widget.EnsureRows(s_mono, 600f);

        widget.Rows.Select(static r => (r.Line.Channel, r.Line.NoticeKind, r.Line.CommandFeedbackCode)).Should().Equal(
            (ChatChannel.Party, SystemNoticeKind.None, CommandFeedbackCode.None),
            (ChatChannel.System, SystemNoticeKind.PlayerNotFound, CommandFeedbackCode.None),
            (ChatChannel.System, SystemNoticeKind.None, CommandFeedbackCode.UnknownCommand));
        state.Log.Unread(ChatTab.System).Should().Be(3, "unread counts follow the channel as before");
        state.Log.Unread(ChatTab.World).Should().Be(0);
    }

    [Fact]
    public void NameMenu_InviteToParty_SendsTheInvite()
    {
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        state.Menu.Open("Ann", new Vector2(40f, 200f));
        List<string> sent = [];
        widget.Connect(new RecordingChatActions(sent));

        // The fifth entry, after Whisper, Block, Trade and Add friend.
        _ = widget.HandleClick(new RecordingChatSession(), new Vector2(50f, 200f + 2f + (24f * 4.5f)), 1280, 720);

        sent.Should().Equal("party Invite 'Ann'");
    }

    [Theory]
    [InlineData(false, 6)]
    [InlineData(true, 7)]
    public void NameMenu_LastEntryReport_FillsTheCommandAndLeavesTheReason(bool officer, int entries)
    {
        ChatPanelState state = new() { CanInviteToGuild = officer };
        ChatPanelWidget widget = new(state);
        state.Menu.Open("ann", new Vector2(40f, 200f));
        state.Menu.Entries.Count.Should().Be(entries);
        RecordingChatSession session = new();

        _ = widget.HandleClick(session, new Vector2(50f, 200f + 2f + (24f * (entries - 0.5f))), 1280, 720);

        state.InputLine.IsTyping.Should().BeTrue();
        state.Draft.Text.Should().Be("/report ann ");
        state.Menu.IsOpen.Should().BeFalse();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void FormatNotice_PlayerReported_NamesBothAndTheReason(string language)
    {
        string previous = GameText.Current.Language;
        GameText.Current.SetLanguage(language).Should().BeTrue();
        try
        {
            string line = ChatLineFormatter.FormatNotice(
                new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.PlayerReported, Args = ["ann", "bob", "insults"] });

            line.Should().Contain("ann").And.Contain("bob").And.Contain("insults").And.NotContain("{").And.NotContain("notice.");
            GameText.Get("chat.menu.report").Should().NotBe("chat.menu.report");
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    [Fact]
    public void FormatNotice_EachPartyRefusal_ReadsAsItsOwnSentence()
    {
        string[] reasons = [PartyRefusal.Unavailable, PartyRefusal.Full, PartyRefusal.NotLeader, PartyRefusal.NoParty, PartyRefusal.NotMember, PartyRefusal.Self];

        string[] lines = [.. reasons.Select(static reason => ChatLineFormatter.FormatNotice(Refusal("Ann", reason)))];

        lines.Should().OnlyHaveUniqueItems().And.NotContain(static l => l.Contains("party_refused", System.StringComparison.Ordinal));
        ChatLineFormatter.FormatNotice(Refusal(string.Empty)).Should().Be(lines[3], "party chat from outside a party carries no reason");
    }

    private static ChatLine Refusal(params string[] args) =>
        new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.PartyRefused, Args = args };

    private static ChatLine Whisper(string name, bool outgoing) =>
        new() { Channel = ChatChannel.Whisper, SenderName = name, Text = "hi", IsOutgoing = outgoing };

    private static void TypeOnTab(ChatPanelState state, string text)
    {
        if (!state.InputLine.IsTyping)
        {
            state.BeginTypingOnTab();
        }

        _ = state.InputLine.Take();
        state.BeginTypingOnTab();
        Append(state, text);
    }

    private static void Append(ChatPanelState state, string text)
    {
        foreach (char c in text)
        {
            _ = state.InputLine.Insert(c);
        }
    }

    private static void Type(ChatPanelState state, string text)
    {
        state.BeginTyping();
        foreach (char c in text)
        {
            _ = state.InputLine.Insert(c);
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
