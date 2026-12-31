// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Exchange.S2C;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Elements.Notices;
using Carbon.Desktop.Hud.Social.Invitations;
using Carbon.Desktop.Input;
using Carbon.Desktop.Networking.Economy;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A press in the trade window names what the player was shown (ADR-059 D6), and a refusal takes nothing away.</summary>
[Collection("GameText")]
public sealed class PlayerTradePressTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly ManualClock _clock = new();
    private readonly WindowRecordStage _stage;
    private readonly PressRecorder _trade = new();
    private readonly PlayerTradeDriver _interaction;

    public PlayerTradePressTests()
    {
        _stage = new WindowRecordStage(_clock, arrange: world => world.Inner.PlayerTrade.Returns(_trade));
        _stage.World.Inner.RemoteEntities.Returns([]);
        _interaction = new PlayerTradeDriver(_stage.World, _stage.Hud, _clock);
    }

    public void Dispose() => _stage.Dispose();

    [Theory]
    [InlineData("en", "+1,000")]
    [InlineData("vi", "+1.000")]
    public void TheGoldSteps_AreWrittenWithTheMarksOfTheLanguage(string language, string thousand)
    {
        string previous = GameText.Current.Language;
        try
        {
            GameText.Current.SetLanguage(language).Should().BeTrue();
            PlayerTradeGoldChips chips = new();

            chips.Label(0).Should().Be("+1");
            chips.Label(PlayerTradeLayout.GoldSteps.Length - 1).Should().Be(thousand);
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    [Fact]
    public void Lock_AfterAStatusCameInSinceTheDrawing_NamesTheDrawnRevision()
    {
        this.Shown(View(revision: 1U));
        this.Arrives(View(revision: 2U) with { MyGold = 5L });

        this.PressLock();

        _trade.Presses.Should().Equal("Lock@1");
    }

    [Fact]
    public void Lock_WhereUnlockStoodAMomentAgo_TakesNoPressUntilThePauseIsOver()
    {
        this.Shown(View(revision: 1U) with { MyLocked = true });
        this.Shown(View(revision: 2U) with { TheirGold = 9L });

        this.PressLock();
        _trade.Presses.Should().BeEmpty();

        _clock.Now += TimeSpan.FromSeconds(1);
        this.PressLock();
        _trade.Presses.Should().Equal("Lock@2");
    }

    [Fact]
    public void Lock_AfterThePartnerOfferedSomethingElse_TakesNoPressForAMoment()
    {
        this.Shown(View(revision: 1U));
        this.Shown(View(revision: 2U) with { TheirLines = [new PlayerTradeLine(0, new ItemSlot(7, 1))] });

        this.PressLock();

        _trade.Presses.Should().BeEmpty();
    }

    [Fact]
    public void Lock_AfterMyOwnOfferChanged_IsNotHeldBack()
    {
        PlayerTradeLine[] theirs = [new(0, new ItemSlot(7, 1))];
        this.Shown(View(revision: 1U) with { TheirLines = theirs });
        this.Shown(View(revision: 2U) with { MyGold = 3L, TheirLines = [theirs[0]] });

        this.PressLock();

        _trade.Presses.Should().Equal("Lock@2");
    }

    [Fact]
    public void Confirm_IsTakenByTheFrameClock_AsItIsDrawn()
    {
        PlayerTradeView locked = View(revision: 1U) with
        {
            Phase = PlayerTradePhase.Locked,
            MyLocked = true,
            TheirLocked = true,
            ConfirmOpensAt = _clock.GetUtcNow().AddSeconds(3),
        };
        this.Shown(locked);

        this.Press(PlayerTradeTarget.Confirm);
        _trade.Presses.Should().BeEmpty("the countdown still runs");

        _clock.Now += TimeSpan.FromSeconds(3);
        this.Shown(locked);
        this.Press(PlayerTradeTarget.Confirm);
        _trade.Presses.Should().Equal("Confirm@1");
    }

    [Fact]
    public void ARefusalThatNamesARequester_LeavesTheirRequestAndItsChatLine()
    {
        PlayerTradeSession session = new(Outbox.Offline, _clock);
        _stage.World.Inner.PlayerTrade.Returns(session);
        using PlayerTradeInvitedEvent invite = new() { RequesterNetworkId = 5, RequesterName = "Ann", ExpiresInSeconds = 20 };
        session.OnInvite(invite);
        ChatLine line = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.TradeInvite, Args = ["Ann"], NoticeId = 1U };
        _stage.State.Chat.Add(line);
        _interaction.Sync();

        using PlayerTradeChangedEvent busy = new() { SessionId = 0, Phase = PlayerTradePhase.Closed, Result = PlayerTradeResult.Busy, PartnerNetworkId = 5 };
        session.OnStatus(busy);
        _interaction.Sync();

        session.Invites.Should().ContainSingle().Which.RequesterName.Should().Be("Ann");
        line.HasOpenOffer.Should().BeTrue();
    }

    [Fact]
    public void TakingBackARequestThatJustEnded_DoesNotDeclineThePartner()
    {
        this.Arrives(View(revision: 1U) with { Phase = PlayerTradePhase.Requested });
        InvitationFeed.Offer(_stage.State, _clock.GetUtcNow(), _stage.State.Invitations);
        _stage.State.Invitations.Arrange(InvitationStack.EnterSeconds);
        _stage.Hud.UiScale.Resize(Width, Height);
        RectangleF card = InvitationLayout.Card(_stage.Hud.UiScale.CanvasWidth, 0);

        // The request ends after the card was drawn and before the click on it.
        _trade.Active = null;
        _interaction.Sync();
        DesktopInputFrame click = this.ClickOn(InvitationLayout.Dismiss(in card));
        _ = _interaction.Requests.HandleCard(in click, Width, Height);

        _trade.Presses.Should().BeEmpty();
    }

    [Fact]
    public void ALineWhoseSlotHoldsAnotherItemByNow_CanStillBeTakenOff()
    {
        _stage.World.Inventory[0] = new ItemSlot(9, 1);
        this.Shown(View(revision: 1U) with { MyLines = [new PlayerTradeLine(0, new ItemSlot(7, 1))] });

        _interaction.HandleWindowInput(this.ClickOn(PlayerTradeLayout.For(Width, Height).Offer(mine: true).SlotRect(0)), Width, Height);

        _trade.Presses.Should().Equal("Offer(0, 0 lines)@1");
    }

    private static PlayerTradeView View(uint revision) =>
        new(1U, PlayerTradePhase.Open, 2UL, "Partner", revision, default, false, false, false, false, 0L, 0L, [], []);

    private void Arrives(PlayerTradeView view)
    {
        _trade.Active = view;
        _stage.State.FrameTime = _clock.GetUtcNow();
        _interaction.Sync();
    }

    // A frame: the push is mirrored and the window drawn.
    private void Shown(PlayerTradeView view)
    {
        this.Arrives(view);
        _stage.Draw(_stage.Hud.PlayerTradeWindow, Width, Height);
    }

    private void PressLock() => this.Press(PlayerTradeTarget.Lock);

    private void Press(PlayerTradeTarget button) =>
        _interaction.HandleWindowInput(this.ClickOn(PlayerTradeLayout.For(Width, Height).Button(button)), Width, Height);

    // A left click in the middle of a canvas rectangle.
    private DesktopInputFrame ClickOn(RectangleF at)
    {
        _stage.Hud.UiScale.Resize(Width, Height);
        float perPixel = _stage.Hud.UiScale.ToCanvas(new Vector2(Width, 0f)).X / Width;
        return default(DesktopInputFrame) with
        {
            LeftClickPressed = true,
            MouseScreenPosition = new Vector2(at.X + (at.Width * 0.5f), at.Y + (at.Height * 0.5f)) / perPixel,
        };
    }

    private sealed class PressRecorder : IPlayerTradeSession
    {
        public List<string> Presses { get; } = [];

        public PlayerTradeView? Active { get; set; }

        public IReadOnlyList<PlayerTradeInviteView> Invites => [];

        public (PlayerTradeResult Result, DateTimeOffset At) LastEnd => default;

        public bool TryRequest(ulong targetNetworkId) => false;

        public bool TryRespond(ulong requesterNetworkId, bool accept)
        {
            this.Presses.Add($"Respond({accept})");
            return true;
        }

        public bool TrySetOffer(PlayerTradeView shown, long gold, ReadOnlySpan<PlayerTradeLine> lines)
        {
            this.Presses.Add($"Offer({gold}, {lines.Length} lines)@{shown.Revision}");
            return true;
        }

        public bool TryLock(PlayerTradeView shown) => this.Press("Lock", shown);

        public bool TryUnlock(PlayerTradeView shown) => this.Press("Unlock", shown);

        public bool TryConfirm(PlayerTradeView shown) => this.Press("Confirm", shown);

        public bool TryCancel(PlayerTradeView shown) => this.Press("Cancel", shown);

        private bool Press(string press, PlayerTradeView shown)
        {
            this.Presses.Add($"{press}@{shown.Revision}");
            return true;
        }
    }
}
