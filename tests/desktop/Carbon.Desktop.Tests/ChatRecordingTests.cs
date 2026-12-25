// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Hud.Chat;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a typed line and an entry of the name menu do: what reaches the sessions, and how the chat stands afterwards.
/// </summary>
[Collection("GameText")]
public sealed class ChatRecordingTests
{
    [Theory]
    [InlineData("hello", "send Nearby '' 'hello'", "Nearby", "")]
    [InlineData("/n hi", "send Nearby '' 'hi'", "Nearby", "")]
    [InlineData("/world hi", "send World '' 'hi'", "World", "")]
    [InlineData("/g hi", "send Guild '' 'hi'", "Guild", "")]
    [InlineData("/p hi", "send Party '' 'hi'", "Party", "")]
    [InlineData("/w Bob hi", "send Whisper 'Bob' 'hi'", "Whisper", "Bob")]
    [InlineData("/r hi", "send Whisper 'Ann' 'hi'", "Whisper", "Ann")]
    [InlineData("/block Bob", "block Bob True", "Nearby", "")]
    [InlineData("/unblock Bob", "block Bob False", "Nearby", "")]
    [InlineData("/friend Bob", "friend Request Bob", "Nearby", "")]
    [InlineData("/unfriend Bob", "friend Remove Bob", "Nearby", "")]
    [InlineData("/gcreate Red Hawks RH", "guild Create '' 'Red Hawks' 'RH'", "Nearby", "")]
    [InlineData("/ginvite Bob", "guild Invite 'Bob' '' ''", "Nearby", "")]
    [InlineData("/gleave", "guild Leave '' '' ''", "Nearby", "")]
    [InlineData("/duel Bob", "duel Bob", "Nearby", "")]
    [InlineData("/war HL", "war HL", "Nearby", "")]
    [InlineData("/invite Bob", "party Invite 'Bob'", "Nearby", "")]
    [InlineData("/pkick Bob", "party Kick 'Bob'", "Nearby", "")]
    [InlineData("/plead Bob", "party Promote 'Bob'", "Nearby", "")]
    [InlineData("/pleave", "party Leave ''", "Nearby", "")]
    [InlineData("/pdisband", "party Disband ''", "Nearby", "")]
    [InlineData("/dance", "command /dance", "Nearby", "")]
    public void Command_ReachesItsSession_AndClosesTheInput(string typed, string effect, string channel, string target)
    {
        System.ArgumentNullException.ThrowIfNull(typed);
        Rig rig = new();
        rig.Receive(Whisper("Ann"));

        rig.Type(typed);
        rig.Submit();

        rig.Effects.Should().Equal(effect);
        rig.Standing().Should().Be(Closed(channel, target));
        // A whisper is recalled with the command that names its player.
        rig.History().Should().Equal(channel == "Whisper" ? $"/w {target} hi" : typed);
        rig.Lines().Should().Equal(SystemNoticeKind.None);
    }

    [Theory]
    [InlineData("/w Bob", "Whisper", "Bob", "All")]
    [InlineData("/r", "Whisper", "Ann", "All")]
    [InlineData("/world", "World", "", "All")]
    [InlineData("/g", "Guild", "", "All")]
    public void Command_ThatOnlySwitches_KeepsTheInputOpen(string typed, string channel, string target, string tab)
    {
        System.ArgumentNullException.ThrowIfNull(typed);
        Rig rig = new();
        rig.Receive(Whisper("Ann"));

        rig.Type(typed);
        rig.Submit();

        rig.Effects.Should().BeEmpty();
        rig.Standing().Should().Be($"typing=True input='' channel={channel} target='{target}' tab={tab}");
        rig.History().Should().Equal(typed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/trust Bob")]
    public void Line_WithNothingForTheChat_SendsNothing(string typed)
    {
        System.ArgumentNullException.ThrowIfNull(typed);
        Rig rig = new();

        rig.Type(typed);
        rig.Submit();

        rig.Effects.Should().BeEmpty();
        rig.Standing().Should().Be(Closed("Nearby", ""));
        rig.Lines().Should().BeEmpty();
    }

    [Theory]
    [InlineData("/w")]
    [InlineData("/block")]
    [InlineData("/r hi")]
    [InlineData("/gcreate Hawks")]
    public void Command_WithoutWhatItNeeds_IsRefusedInTheLog(string typed)
    {
        System.ArgumentNullException.ThrowIfNull(typed);
        Rig rig = new();

        rig.Type(typed);
        rig.Submit();

        rig.Effects.Should().BeEmpty();
        rig.Standing().Should().Be(Closed("Nearby", ""));
        rig.History().Should().Equal(typed);
        rig.Lines().Should().Equal(SystemNoticeKind.MessageRejected);
    }

    [Fact]
    public void WorldLine_ThePlayerCannotPay_StaysAndFlashesTheFee()
    {
        Rig rig = new(fee: 5);

        rig.Type("/world ore");
        rig.Submit(diamonds: 4);

        rig.Effects.Should().BeEmpty();
        rig.Standing().Should().Be("typing=True input='/world ore' channel=World target='' tab=All");
        rig.FeeFlashes().Should().BeTrue();
        rig.History().Should().BeEmpty();
        rig.TooLong().Should().Be(0);
    }

    [Fact]
    public void WorldLine_ThePlayerCanPay_IsSent()
    {
        Rig rig = new(fee: 5);

        rig.Type("/world ore");
        rig.Submit(diamonds: 5);

        rig.Effects.Should().Equal("send World '' 'ore'");
        rig.FeeFlashes().Should().BeFalse();
    }

    [Fact]
    public void Line_TooLongToSend_StaysAndIsCounted()
    {
        Rig rig = new();
        string typed = "/w Bob " + new string('x', ChatLimits.MaxTextLength + 1);

        rig.PutBack(typed);
        rig.Submit();

        rig.Effects.Should().BeEmpty();
        rig.Standing().Should().Be($"typing=True input='{typed}' channel=Whisper target='Bob' tab=All");
        rig.History().Should().BeEmpty();
        rig.TooLong().Should().Be(1);
    }

    [Fact]
    public void PlainLine_WithNobodyToWhisperTo_Stays()
    {
        Rig rig = new();
        rig.SelectTab(ChatTab.Whisper);

        rig.Type("secret");
        rig.Submit();

        rig.Effects.Should().BeEmpty();
        rig.Standing().Should().Be("typing=True input='secret' channel=Whisper target='' tab=Whisper");
        rig.History().Should().BeEmpty();
        rig.Lines().Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, 0, "", "typing=True input='' channel=Whisper target='Ann' tab=All")]
    [InlineData(false, 1, "block Ann True", null)]
    [InlineData(false, 2, "trade 7", null)]
    [InlineData(false, 3, "friend Request Ann", null)]
    [InlineData(false, 4, "party Invite 'Ann'", null)]
    [InlineData(false, 5, "", "typing=True input='/report Ann ' channel=Nearby target='' tab=All")]
    [InlineData(true, 0, "", "typing=True input='' channel=Whisper target='Ann' tab=All")]
    [InlineData(true, 1, "block Ann True", null)]
    [InlineData(true, 2, "trade 7", null)]
    [InlineData(true, 3, "friend Request Ann", null)]
    [InlineData(true, 4, "party Invite 'Ann'", null)]
    [InlineData(true, 5, "guild Invite 'Ann' '' ''", null)]
    [InlineData(true, 6, "", "typing=True input='/report Ann ' channel=Nearby target='' tab=All")]
    public void MenuEntry_DoesItsOneThing_AndClosesTheMenu(bool officer, int entry, string effect, string? standing)
    {
        Rig rig = new(officer: officer);
        rig.OpenMenu("Ann", 7UL);

        rig.ClickEntry(entry).Should().BeTrue();

        _ = effect ?? throw new System.ArgumentNullException(nameof(effect));
        rig.Effects.Should().Equal(effect.Split(';', System.StringSplitOptions.RemoveEmptyEntries));
        rig.Standing().Should().Be(standing ?? Closed("Nearby", ""));
        rig.MenuIsOpen().Should().BeFalse();
    }

    [Fact]
    public void MenuTrade_WithAnUnknownPlayer_AsksNobody()
    {
        Rig rig = new();
        rig.OpenMenu("Ann", 0UL);

        rig.ClickEntry(2).Should().BeTrue();

        rig.Effects.Should().BeEmpty();
    }

    [Fact]
    public void ClickBesideTheMenu_OnlyClosesIt()
    {
        Rig rig = new();
        rig.OpenMenu("Ann", 7UL);

        rig.Click(new Vector2(900f, 40f)).Should().BeFalse("the click falls through to the world");

        rig.Effects.Should().BeEmpty();
        rig.MenuIsOpen().Should().BeFalse();
    }

    private static string Closed(string channel, string target) => $"typing=False input='' channel={channel} target='{target}' tab=All";

    private static ChatLine Whisper(string name) => new() { Channel = ChatChannel.Whisper, SenderName = name, Text = "hi" };

    /// <summary>The chat and every session it speaks to; the only part of this file that names a member of the chat.</summary>
    private sealed class Rig
    {
        private static readonly Vector2 s_anchor = new(40f, 200f);

        private readonly ChatPanelState _state = new();
        private readonly ChatPanelWidget _widget;
        private readonly IChatSession _chat = Substitute.For<IChatSession>();
        private readonly ISocialSession _social = Substitute.For<ISocialSession>();
        private readonly IPlayerTradeSession _trade = Substitute.For<IPlayerTradeSession>();

        public Rig(int fee = 0, bool officer = false)
        {
            _state.WorldFee = fee;
            _state.CanInviteToGuild = officer;
            _widget = new ChatPanelWidget(_state);
            _chat.WorldFeeDiamonds.Returns(fee);
            _chat.TrySend(default, null!, null!).ReturnsForAnyArgs(c => this.Note($"send {c[0]} '{c[1]}' '{c[2]}'"));
            _chat.TrySendCommand(null!).ReturnsForAnyArgs(c => this.Note($"command {c[0]}"));
            _chat.TrySetBlocked(null!, default).ReturnsForAnyArgs(c => this.Note($"block {c[0]} {c[1]}"));
            _social.TryFriend(default, null!).ReturnsForAnyArgs(c => this.Note($"friend {c[0]} {c[1]}"));
            _social.TryGuild(default, null!).ReturnsForAnyArgs(c => this.Note($"guild {c[0]} '{c[1]}' '{c[2]}' '{c[3]}'"));
            _trade.TryRequest(default).ReturnsForAnyArgs(c => this.Note($"trade {c[0]}"));
        }

        public List<string> Effects { get; } = [];

        public void Receive(ChatLine line) => _state.Add(line);

        public void SelectTab(ChatTab tab) => _state.SelectTab(tab);

        public void Type(string text)
        {
            _state.BeginTyping();
            foreach (char c in text)
            {
                _ = _state.AppendChar(c);
            }
        }

        public void PutBack(string text) => _state.RestoreInput(text);

        public void Submit(long diamonds = 100L) =>
            _widget.Submit(
                _chat,
                diamonds,
                _social,
                name => _ = this.Note($"duel {name}"),
                tag => _ = this.Note($"war {tag}"),
                (action, name) => _ = this.Note($"party {action} '{name}'"));

        public void OpenMenu(string name, ulong senderId) => _state.OpenMenu(name, s_anchor, senderId);

        public bool ClickEntry(int entry) => this.Click(new Vector2(s_anchor.X + 10f, s_anchor.Y + 2f + (24f * (entry + 0.5f))));

        public bool Click(Vector2 mouse) =>
            _widget.HandleClick(_chat, mouse, 1280, 720, _social, _trade, (action, name) => _ = this.Note($"party {action} '{name}'"));

        public string Standing() =>
            $"typing={_state.IsTyping} input='{_state.Input}' channel={_state.InputChannel} target='{_state.WhisperTarget}' tab={_state.ActiveTab}";

        public IEnumerable<string> History() => Enumerable.Range(0, _state.History.Count).Select(i => _state.History[i]);

        public IEnumerable<SystemNoticeKind> Lines() => Enumerable.Range(0, _state.Log.Count).Select(i => _state.Log[i].NoticeKind);

        public bool FeeFlashes() => _state.FeeRefusalSeconds > 0f;

        public int TooLong() => _state.TooLongRefusals;

        public bool MenuIsOpen() => _state.IsMenuOpen;

        private bool Note(string effect)
        {
            this.Effects.Add(effect);
            return true;
        }
    }
}
