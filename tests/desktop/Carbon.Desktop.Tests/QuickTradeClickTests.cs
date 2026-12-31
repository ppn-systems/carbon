// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Items.Exchange;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Clicks made before the server answered add up in the player trade's offer.</summary>
public sealed class QuickTradeClickTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _world = new();
    private readonly HudUiState _state = new();
    private readonly List<string> _sent = [];
    private readonly HudOverlayRenderer _hud;
    private readonly PlayerTradeDriver _interaction;

    public QuickTradeClickTests()
    {
        _world.Inner.PlayerTrade.Returns(new Recorder(_sent));
        _world.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        _world.Inventory[1] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        _hud = new HudOverlayRenderer(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state);
        _interaction = new PlayerTradeDriver(_world, _hud, new ManualClock());
        _hud.PlayerTradeWindow.Show(View());
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void TwoQuickClicks_OfferBothStacks()
    {
        this.ClickBag(0);
        this.ClickBag(1);

        _sent.Should().Equal("0x1", "0x1 1x1");
    }

    [Fact]
    public void AClickAfterARefusal_BuildsOnWhatTheServerHolds()
    {
        this.ClickBag(0);
        _hud.PlayerTradeWindow.Show(View() with { Refusal = PlayerTradeResult.OfferChanged });
        this.ClickBag(1);

        _sent.Should().Equal("0x1", "1x1");
    }

    [Fact]
    public void APushWithoutMyOffer_DoesNotDropWhatIsOnItsWay()
    {
        this.ClickBag(0);
        _hud.PlayerTradeWindow.Show(View() with { TheirGold = 5L });
        this.ClickBag(1);

        _sent.Last().Should().Be("0x1 1x1");
    }

    private static PlayerTradeView View() =>
        new(1u, PlayerTradePhase.Open, 2UL, "Partner", 0u, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []);

    private void ClickBag(int slot)
    {
        PlayerTradeLayout layout = PlayerTradeLayout.For(Width, Height);
        RectangleF cell = layout.Bag.SlotRect(slot);
        DesktopInputFrame input = default(DesktopInputFrame) with
        {
            LeftClickPressed = true,
            MouseScreenPosition = new Vector2(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f)),
        };
        _interaction.HandleWindowInput(input, Width, Height);
    }

    private sealed class Recorder(List<string> sent) : IPlayerTradeSession
    {
        public PlayerTradeView? Active => null;

        public IReadOnlyList<PlayerTradeInviteView> Invites => [];

        public (PlayerTradeResult Result, DateTimeOffset At) LastEnd => default;

        public bool TryRequest(ulong targetNetworkId) => false;

        public bool TryRespond(ulong requesterNetworkId, bool accept) => false;

        public bool TrySetOffer(PlayerTradeView shown, long gold, ReadOnlySpan<PlayerTradeLine> lines)
        {
            string[] offer = new string[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                offer[i] = $"{lines[i].BagSlot}x{lines[i].Item.Quantity}";
            }

            sent.Add(string.Join(' ', offer));
            return true;
        }

        public bool TryLock(PlayerTradeView shown) => false;

        public bool TryUnlock(PlayerTradeView shown) => false;

        public bool TryConfirm(PlayerTradeView shown) => false;

        public bool TryCancel(PlayerTradeView shown) => false;
    }
}
