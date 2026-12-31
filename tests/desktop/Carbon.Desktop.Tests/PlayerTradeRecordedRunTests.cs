// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Targeting;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Notices;
using Carbon.Desktop.Hud.Social.Invitations;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A run through everything the client does in a trade between two players and on the target frame: frame by frame, what is
/// sent, said and played, and what the HUD holds.
/// </summary>
public sealed class PlayerTradeRecordedRunTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly string[] s_expected =
    [
        "two requests: sfx Invite; [window -, card -, asked Ann+Bo, chat Ann+Bo, targets , whisper ]",
        "decline Ann on the card: Respond(5,False)",
        "after the answer: sfx Invite; [window -, card -, asked Bo, chat Bo, targets , whisper ]",
        "Bo answered in chat: [window -, card -, asked , chat , targets , whisper ]",
        "my request waits: [window -, card Cara, asked , chat , targets , whisper ]",
        "take it back: Send(Cancel)",
        "taken back: sfx Ended; says 'Trade cancelled'; [window -, card -, asked , chat , targets , whisper ]",
        "the window opens: [window 4.1, card -, asked , chat , targets , whisper ]",
        "right bag 1: Offer(0g 1:8x1)",
        "right bag 1 again: Offer(0g 1:8x2)",
        "left bag 0: Offer(0g 1:8x2 0:7x20)",
        "left bag 0, all in: ",
        "left empty bag slot: ",
        "pushed back: ",
        "right offer 0: Offer(0g 1:8x1 0:7x20)",
        "left offer 1: Offer(0g 1:8x1)",
        "left offer past the lines: ",
        "right bag 2: Offer(0g 1:8x1 2:9x1)",
        "left their offer: ",
        "left chip 0: Offer(1g 1:8x1 2:9x1)",
        "left chip 1: Offer(11g 1:8x1 2:9x1)",
        "left chip 2: Offer(111g 1:8x1 2:9x1)",
        "left chip 3: Offer(500g 1:8x1 2:9x1)",
        "left chip 4: Offer(0g 1:8x1 2:9x1)",
        "left chip 3: Offer(500g 1:8x1 2:9x1)",
        "right chip 0: Offer(499g 1:8x1 2:9x1)",
        "right chip 1: Offer(489g 1:8x1 2:9x1)",
        "right chip 2: Offer(389g 1:8x1 2:9x1)",
        "right chip 3: Offer(0g 1:8x1 2:9x1)",
        "right chip 4: ",
        "right chip 0 with no gold: ",
        "refused: ",
        "left chip 0 after a refusal: Offer(8g 1:8x1)",
        "left chip 0 on its way: Offer(9g 1:8x1)",
        "left chip 0 after no answer: Offer(8g 1:8x1)",
        "offers stand: [window 4.7, card -, asked , chat , targets , whisper ]",
        "lock: Send(Lock); sfx Button",
        "locked: ",
        "bag while locked: ",
        "unlock: Send(Unlock); sfx Button",
        "they locked: ",
        "lock again: Send(Lock); sfx Button",
        "both locked: ",
        "confirm in the countdown: ",
        "countdown over: ",
        "confirm: Send(Confirm); sfx Button",
        "confirmed: ",
        "confirm again: ",
        "they confirmed: sfx Completed; says 'Trade complete'; [window -, card -, asked , chat , targets , whisper ]",
        "another trade: [window 5.1, card -, asked , chat , targets , whisper ]",
        "Escape: Send(Cancel); [window -, card -, asked , chat , targets , whisper ]",
        "and another: [window 6.1, card -, asked , chat , targets , whisper ]",
        "cancel: Send(Cancel); [window -, card -, asked , chat , targets , whisper ]",
        "gone: sfx Ended; says 'Player left'",
        "three targets: [window -, card -, asked , chat , targets 5+6+7, whisper ]",
        "icon Trade: Request(5); says 'Sending a trade request...'",
        "icon Whisper: [window -, card -, asked , chat , targets 5+6+7, whisper Ann]",
        "icon Friend: Friend(Request,Ann)",
        "icon Guild: Guild(Invite,Ann)",
        "icon Duel: Duel(Invite,5); says 'Sending a duel invitation...'",
        "icon Party: Party(Invite,Ann)",
        "a disabled icon: ",
        "the second row: [window -, card -, asked , chat , targets 7+5+6, whisper Ann]",
        "the card: [window -, card -, asked , chat , targets 5+6+7, whisper Ann]",
        "the world: ",
        "Ann leaves view: [window -, card -, asked , chat , targets 6+7, whisper Ann]",
    ];

    private readonly SubstituteWorldSession _world = new();
    private readonly ManualClock _clock = new();
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;
    private readonly FakeTrade _trade;
    private readonly PlayerTradeDriver _interaction;
    private readonly PlayerTargetFrame _targetFrame;
    private readonly List<string> _calls = [];
    private readonly List<string> _record = [];
    private readonly List<(string Sender, ChatLine Line)> _offers = [];
    private readonly List<RemoteEntityView> _remotes = [];
    private string _shown = string.Empty;
    private uint _notice;

    public PlayerTradeRecordedRunTests()
    {
        _trade = new FakeTrade(_calls);
        _world.Inner.PlayerTrade.Returns(_trade);
        _world.Inner.RemoteEntities.Returns(_remotes);
        _world.Inner.LocalPlayerGold.Returns(500L);
        _world.Social = Substitute.For<global::Carbon.Desktop.Abstractions.Social.ISocialSession>();
        _world.Social.FriendRequests.TryRequest(default!).ReturnsForAnyArgs(c => this.Sent($"Friend(Request,{c.ArgAt<string>(0)})"));
        _world.Social.GuildRequests.TryInvite(default!).ReturnsForAnyArgs(c => this.Sent($"Guild(Invite,{c.ArgAt<string>(0)})"));
        _world.Inner.Parties.TryInvite(default!).ReturnsForAnyArgs(c => this.Sent($"Party(Invite,{c.ArgAt<string>(0)})"));
        _world.Inner.Duels.TryInvite(default).ReturnsForAnyArgs(c => this.Sent($"Duel(Invite,{c.ArgAt<ulong>(0)})"));
        _world.Inventory[0] = new ItemSlot(7, 20);
        _world.Inventory[1] = new ItemSlot(8, 5);
        _world.Inventory[2] = new ItemSlot(9, 1);
        _hud = new HudOverlayRenderer(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state, time: _clock);
        _interaction = new PlayerTradeDriver(_world, _hud, _clock);
        _targetFrame = new PlayerTargetFrame(_world, ((IWorldSession)_world).Duels, ((IWorldSession)_world).Parties, ((IWorldSession)_world).PlayerTrade, ((IWorldSession)_world).Social, _hud);
        _interaction.SfxCue += cue => _calls.Add("sfx " + cue);
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void TheRun_SendsSaysAndShowsWhatItAlwaysDid()
    {
        this.AskedByTwo();
        this.AskingAndTakingItBack();
        this.AnOpenTrade();
        this.LocksCountdownAndConfirms();
        this.ClosingTheWindow();
        this.TheTargetFrame();

        _record.Should().Equal(s_expected);
    }

    private void AskedByTwo()
    {
        this.Offered("Ann");
        this.Offered("Bo");
        _trade.Invites = [this.Invite(5UL, "Ann"), this.Invite(6UL, "Bo")];
        this.Step("two requests");
        this.ClickCard("decline Ann on the card", 0, accept: false);
        this.Step("after the answer");

        // Bo's is answered in the chat: the session drops it.
        _trade.Invites = [];
        this.Step("Bo answered in chat");
    }

    private void AskingAndTakingItBack()
    {
        _trade.Active = View(3U, PlayerTradePhase.Requested);
        this.Step("my request waits");
        this.ClickCard("take it back", 0, accept: false);
        _trade.Active = null;
        _trade.LastEnd = (PlayerTradeResult.Cancelled, _clock.GetUtcNow());
        this.Step("taken back");
    }

    private void AnOpenTrade()
    {
        PlayerTradeView open = View(4U, PlayerTradePhase.Open);
        _trade.Active = open;
        this.Step("the window opens");

        // Three clicks before the first answer.
        this.Click("right bag 1", Layout.Bag.SlotRect(1), right: true);
        this.Click("right bag 1 again", Layout.Bag.SlotRect(1), right: true);
        this.Click("left bag 0", Layout.Bag.SlotRect(0));
        this.Click("left bag 0, all in", Layout.Bag.SlotRect(0));
        this.Click("left empty bag slot", Layout.Bag.SlotRect(10));

        _trade.Active = open with { MyLines = [Line(1, 8, 2), Line(0, 7, 20)] };
        this.Step("pushed back");
        this.Click("right offer 0", Layout.Offer(mine: true).SlotRect(0), right: true);
        this.Click("left offer 1", Layout.Offer(mine: true).SlotRect(1));
        this.Click("left offer past the lines", Layout.Offer(mine: true).SlotRect(5));
        this.Click("right bag 2", Layout.Bag.SlotRect(2), right: true);
        this.Click("left their offer", Layout.Offer(mine: false).SlotRect(0));
        for (int chip = 0; chip < PlayerTradeLayout.GoldChipCount; chip++)
        {
            this.Click($"left chip {chip}", Layout.GoldChip(chip));
        }

        this.Click("left chip 3", Layout.GoldChip(3));
        for (int chip = 0; chip < PlayerTradeLayout.GoldChipCount; chip++)
        {
            this.Click($"right chip {chip}", Layout.GoldChip(chip), right: true);
        }

        this.Click("right chip 0 with no gold", Layout.GoldChip(0), right: true);

        _trade.Active = open with { MyLines = [Line(1, 8, 1)], MyGold = 7L, Refusal = PlayerTradeResult.OfferChanged };
        this.Step("refused");
        this.Click("left chip 0 after a refusal", Layout.GoldChip(0));
        this.Click("left chip 0 on its way", Layout.GoldChip(0));
        _clock.Now += TimeSpan.FromSeconds(3.5);
        this.Click("left chip 0 after no answer", Layout.GoldChip(0));
    }

    private void LocksCountdownAndConfirms()
    {
        PlayerTradeView open = View(4U, PlayerTradePhase.Open) with { Revision = 7U, MyLines = [Line(1, 8, 1)], MyGold = 8L };
        _trade.Active = open;
        this.Step("offers stand");
        this.Click("lock", Layout.Button(PlayerTradeTarget.Lock));
        _trade.Active = open with { MyLocked = true };
        this.Step("locked");
        this.Click("bag while locked", Layout.Bag.SlotRect(0));
        this.Click("unlock", Layout.Button(PlayerTradeTarget.Lock));
        _trade.Active = open with { TheirLocked = true };
        this.Wait("they locked");
        this.Click("lock again", Layout.Button(PlayerTradeTarget.Lock));
        PlayerTradeView locked = open with
        {
            Phase = PlayerTradePhase.Locked,
            MyLocked = true,
            TheirLocked = true,
            ConfirmOpensAt = _clock.GetUtcNow().AddSeconds(3),
        };
        _trade.Active = locked;
        this.Step("both locked");
        this.Click("confirm in the countdown", Layout.Button(PlayerTradeTarget.Confirm));
        this.Wait("countdown over", 4);
        this.Click("confirm", Layout.Button(PlayerTradeTarget.Confirm));
        _trade.Active = locked with { MyConfirmed = true };
        this.Step("confirmed");
        this.Click("confirm again", Layout.Button(PlayerTradeTarget.Confirm));
        _trade.Active = null;
        _trade.LastEnd = (PlayerTradeResult.Completed, _clock.GetUtcNow());
        this.Wait("they confirmed");
    }

    private void ClosingTheWindow()
    {
        _trade.Active = View(5U, PlayerTradePhase.Open);
        this.Step("another trade");
        _hud.PlayerTradeWindow.Show(null);
        this.Step("Escape");
        _trade.Active = View(6U, PlayerTradePhase.Open);
        this.Step("and another");
        this.Click("cancel", Layout.Button(PlayerTradeTarget.Cancel));
        _trade.Active = null;
        _trade.LastEnd = (PlayerTradeResult.Disconnected, _clock.GetUtcNow().AddSeconds(1));
        this.Step("gone");
    }

    private void TheTargetFrame()
    {
        _remotes.Add(Player(5UL, "Ann"));
        _remotes.Add(Player(6UL, "Bo"));
        _remotes.Add(Player(7UL, "Cy"));
        _state.PlayerTargetActions = (1 << PlayerTargetWidget.Icons.Length) - 1;
        _state.FocusPlayerTarget(7UL);
        _state.FocusPlayerTarget(6UL);
        _state.FocusPlayerTarget(5UL);
        this.Step("three targets");
        for (int i = 0; i < PlayerTargetWidget.Icons.Length; i++)
        {
            this.Click($"icon {PlayerTargetWidget.Icons[i]}", PlayerTargetWidget.IconRect(i, _hud.Surface.LeftColumn.TargetTop));
        }

        _state.PlayerTargetActions = PlayerTargetWidget.TradeOnly;
        this.Click("a disabled icon", PlayerTargetWidget.IconRect(PlayerTargetWidget.PartyIcon, _hud.Surface.LeftColumn.TargetTop));
        this.Click("the second row", PlayerTargetWidget.RowRect(1, _hud.Surface.LeftColumn.TargetTop));
        this.Click("the card", new RectangleF(PlayerTargetWidget.CardRect(_hud.Surface.LeftColumn.TargetTop).X + 2f, _hud.Surface.LeftColumn.TargetTop + 2f, 2f, 2f));
        this.Click("the world", new RectangleF(900f, 500f, 2f, 2f));
        _remotes.RemoveAt(0);
        this.Step("Ann leaves view");
    }

    private static PlayerTradeLayout Layout => PlayerTradeLayout.For(Width, Height);

    private static PlayerTradeView View(uint session, PlayerTradePhase phase) =>
        new(session, phase, 2UL, "Cara", 1U, default, false, false, false, false, 0L, 0L, [], []);

    private static PlayerTradeLine Line(ushort slot, uint item, int units) => new(slot, new ItemSlot(item, units));

    private static RemoteEntityView Player(ulong id, string name) =>
        new(id, EntityKind.Player, name, Vector2.Zero, Vector2.Zero, 8f, 50f, 50f);

    private PlayerTradeInviteView Invite(ulong id, string name) => new(id, name, _clock.GetUtcNow(), _clock.GetUtcNow().AddSeconds(20));

    private bool Sent(string call)
    {
        _calls.Add(call);
        return true;
    }

    private void Offered(string sender)
    {
        ChatLine line = new() { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.TradeInvite, Args = [sender], NoticeId = ++_notice };
        _state.Chat.Add(line);
        _offers.Add((sender, line));
    }

    // One frame as the scene runs it: the mirror, then the click for the window or the HUD.
    private void Step(string name, DesktopInputFrame input = default)
    {
        _state.FrameTime = _clock.GetUtcNow();
        _targetFrame.Prune();
        _interaction.Sync();
        if (_hud.PlayerTradeWindow.Content is not null)
        {
            _interaction.HandleWindowInput(input, Width, Height);
        }
        else
        {
            this.PressHud(input);
        }

        this.Write(name);
    }

    private void PressHud(DesktopInputFrame input) => _ = _interaction.Requests.HandleCard(input, Width, Height) || _targetFrame.HandleClick(input, Width, Height);

    // Long enough that no control still pauses after turning into something else.
    private void Wait(string name, int seconds = 1)
    {
        this.Step(name);
        _clock.Now += TimeSpan.FromSeconds(seconds);
    }

    private void Click(string name, RectangleF at, bool right = false)
    {
        _hud.UiScale.Resize(Width, Height);
        float perPixel = _hud.UiScale.ToCanvas(new Vector2(Width, 0f)).X / Width;
        Vector2 centre = new(at.X + (at.Width * 0.5f), at.Y + (at.Height * 0.5f));
        this.Step(name, default(DesktopInputFrame) with
        {
            LeftClickPressed = !right,
            RightClickPressed = right,
            MouseScreenPosition = centre / perPixel,
        });
    }

    private void ClickCard(string name, int index, bool accept)
    {
        InvitationFeed.Offer(_state, _clock.GetUtcNow(), _state.Invitations);
        _state.Invitations.Arrange(InvitationStack.EnterSeconds);
        _hud.UiScale.Resize(Width, Height);
        RectangleF card = InvitationLayout.Card(_hud.UiScale.CanvasWidth, index);
        this.Click(name, accept ? InvitationLayout.Accept(in card) : InvitationLayout.Dismiss(in card));
    }

    private void Write(string name)
    {
        List<string> parts = [.. _calls];
        _calls.Clear();
        for (int i = 0; i < _hud.Toasts.Count; i++)
        {
            parts.Add($"says '{_hud.Toasts.DisplayText(i)}'");
        }

        _hud.Toasts.Step(60f);
        _hud.Toasts.Step(60f);
        string window = _hud.PlayerTradeWindow.Content is { } t ? $"{t.SessionId}.{t.Revision}" : "-";
        string hud = $"window {window}, card {_state.TradeRequest?.Name ?? "-"}, asked {string.Join('+', _state.TradeInvites.Select(i => i.RequesterName))}, "
            + $"chat {string.Join('+', _offers.Where(o => o.Line.HasOpenOffer).Select(o => o.Sender))}, targets {string.Join('+', _state.PlayerTargets)}, "
            + $"whisper {_state.Chat.Address.WhisperTarget}";
        if (hud != _shown)
        {
            parts.Add("[" + hud + "]");
            _shown = hud;
        }

        _record.Add($"{name}: {string.Join("; ", parts)}");
    }

    private sealed class FakeTrade(List<string> calls) : IPlayerTradeSession
    {
        public PlayerTradeView? Active { get; set; }

        public IReadOnlyList<PlayerTradeInviteView> Invites { get; set; } = [];

        public (PlayerTradeResult Result, DateTimeOffset At) LastEnd { get; set; }

        public bool TryRequest(ulong targetNetworkId) => this.Sent($"Request({targetNetworkId})");

        public bool TryRespond(ulong requesterNetworkId, bool accept)
        {
            this.Invites = [.. this.Invites.Where(i => i.RequesterNetworkId != requesterNetworkId)];
            return this.Sent($"Respond({requesterNetworkId},{accept})");
        }

        public bool TrySetOffer(PlayerTradeView shown, long gold, ReadOnlySpan<PlayerTradeLine> lines)
        {
            string offer = string.Empty;
            foreach ((ushort slot, ItemSlot item) in lines)
            {
                offer += $" {slot}:{item.ItemId}x{item.Quantity}";
            }

            return this.Sent($"Offer({gold}g{offer})");
        }

        public bool TryLock(PlayerTradeView shown) => this.Sent("Send(Lock)");

        public bool TryUnlock(PlayerTradeView shown) => this.Sent("Send(Unlock)");

        public bool TryConfirm(PlayerTradeView shown) => this.Sent("Send(Confirm)");

        public bool TryCancel(PlayerTradeView shown) => this.Sent("Send(Cancel)");

        private bool Sent(string call)
        {
            calls.Add(call);
            return true;
        }
    }
}
