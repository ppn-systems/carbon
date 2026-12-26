// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Input;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Trade;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Gameplay.Trade;

/// <summary>
/// The scene's side of trading with village traders (ADR-025): which trader a click talks to (E goes through
/// <see cref="InteractionController"/>), when the window opens and closes, and routing the mouse to
/// <see cref="TradeWindowController"/>, which stages trades in the basket and cart (D18). Closing the window, by any
/// route, returns everything staged. The server validates every request.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the window.</param>
/// <param name="options">Desktop options (the screenshot tool's <c>CARBON_OPEN_TRADER</c>).</param>
/// <param name="isTrader">Identifies trader NPCs.</param>
/// <param name="openForge">Opens the forge enhancement window (ADR-024): the blacksmith's Enhance button hands off to it.</param>
/// <param name="openRepair">Opens the repair window at the blacksmith (ADR-028): the blacksmith's Repair button hands off to it.</param>
/// <param name="time">Clock of the restock countdown and its retry; the system clock when <see langword="null"/>.</param>
internal sealed class TradeInteraction(
    IWorldSession session,
    HudOverlayRenderer hud,
    DesktopOptions options,
    TraderFilter isTrader,
    Func<bool> openForge,
    Action openRepair,
    TimeProvider? time = null)
{
    /// <summary>UI: distance in world pixels beyond which an open trade window closes.</summary>
    private const float WindowRadius = 190f;

    /// <summary>UI: a click on an NPC within this many world pixels of it talks to it.</summary>
    private const float ClickRadius = 24f;

    /// <summary>UI: how long a request for new stock may go unanswered before it is sent again.</summary>
    private static readonly TimeSpan s_restockRetry = TimeSpan.FromSeconds(5);

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly TraderFilter _isTrader = isTrader ?? throw new ArgumentNullException(nameof(isTrader));
    private readonly Func<bool> _openForge = openForge ?? throw new ArgumentNullException(nameof(openForge));
    private readonly Action _openRepair = openRepair ?? throw new ArgumentNullException(nameof(openRepair));
    private readonly TradeWindowController _window = new(hud.State.TradeBasket);
    private bool _shown;
    private bool _previewed;

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    // Who was last asked for new stock, and when: an unanswered request is repeated, but not on every frame.
    private ulong _restockAskedOf;
    private long _restockAskedAt;

    /// <summary>Gets whether a screenshot should wait for the trader window (up to <paramref name="frame"/> 150).</summary>
    public bool IsCaptureWaiting(int frame) => _options.OpenTrader && _session.Trading.ActiveTrader is null && frame < 150;

    /// <summary>
    /// Mirrors the server's stock into the HUD once per frame. The window closes when the HUD closed it (Escape, X, a click
    /// outside, another window) or the trader is out of reach; when the restock time is up it asks for the new stock; a
    /// screenshot run opens the nearest trader.
    /// </summary>
    public void Sync(int frame)
    {
        ITraderSession trading = _session.Trading;
        TraderView? active = trading.ActiveTrader;
        if (active is not null &&
            ((_shown && _hud.State.Trader is null) || _hud.State.ShowPlayerModal || _hud.State.ShowForgeModal || _hud.State.Repair.IsOpen || !this.IsNear(active.TraderNetworkId, WindowRadius)))
        {
            trading.Close();
            active = null;
        }

        _hud.State.Trader = active;
        if (active is null)
        {
            _hud.State.TradeStockScrollOffset = 0;
        }
        else
        {
            int maxScroll = Math.Max(0, active.ItemIds.Length - TradeModalLayout.MaxStockRows);
            _hud.State.TradeStockScrollOffset = Math.Clamp(_hud.State.TradeStockScrollOffset, 0, maxScroll);
            this.AskForRestock(trading, active);
        }

        _shown = active is not null;
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        _window.Sync(active, bag, trading);
        _hud.State.TradeDragSlot = _window.DraggedSlot;
        if (active is not null)
        {
            this.StagePreview(active, bag);
        }

        if (_options.OpenTrader && active is null && frame >= 6 && frame % 10 == 6 &&
            this.TryFindNearest(_session.LocalPlayerInterpolatedPosition, WindowRadius, out ulong nearest))
        {
            _ = trading.TryOpen(nearest);
        }
    }

    // The server sends stock only when asked, and answers only within its reach, which is shorter than the window's.
    // A wandering trader does not restock: its window counts to its departure.
    private void AskForRestock(ITraderSession trading, TraderView active)
    {
        ulong trader = active.TraderNetworkId;
        if (!TradeWindowRules.BuysFromPlayers(active) || active.SecondsUntilRestock(_time.GetUtcNow()) != 0 ||
            !this.IsNear(trader, StationReach.NpcPx))
        {
            return;
        }

        bool justAsked = trader == _restockAskedOf && _time.GetElapsedTime(_restockAskedAt) < s_restockRetry;
        if (!justAsked && trading.TryOpen(trader))
        {
            _restockAskedOf = trader;
            _restockAskedAt = _time.GetTimestamp();
        }
    }

    /// <summary>Opens the trader under the cursor.</summary>
    public bool TryClick(Vector2 aimWorld) =>
        this.TryFindClicked(aimWorld, out ulong trader) && _session.Trading.TryOpen(trader);

    /// <summary>Finds the trader a click at <paramref name="aimWorld"/> is on.</summary>
    public bool TryFindClicked(Vector2 aimWorld, out ulong networkId) => this.TryFindNearest(aimWorld, ClickRadius, out networkId);

    /// <summary>
    /// Handles the mouse in the open window, once a frame: the X or a click outside closes it (returning what is staged);
    /// Repair and Enhance hand off to their windows at a blacksmith (ADR-025 D17); everything else stages trades.
    /// </summary>
    public void HandleWindowInput(DesktopInputFrame input, int width, int height)
    {
        if (_hud.State.Trader is not TraderView trader)
        {
            return;
        }

        Vector2 mouse = input.MouseScreenPosition;
        if (input.LeftClickPressed &&
            (_hud.Input.TryHitTestModalCloseButton(mouse, width, height) || !_hud.Input.IsPointInActiveModal(mouse, width, height)))
        {
            _hud.State.Trader = null;
            return;
        }

        // The window is laid out on the UI-scale canvas: hit-test and drag there.
        (mouse, int canvasWidth, int canvasHeight) = CanvasPointer.Of(_hud, mouse, width, height);
        // The bars of the two lists keep the pointer while it pages or drags them.
        if (_hud.TradeWindow.HandleScrollBars(mouse, input.LeftClickPressed, input.LeftMouseDown, canvasWidth, canvasHeight))
        {
            return;
        }

        TradeWindowHit hit = TradeModalWidget.HitTest(mouse, trader, _hud.State.TradeBasket, _session, canvasWidth, canvasHeight, _hud.State.TradeStockScrollOffset);
        if (input.LeftClickPressed && hit.Target == TradeWindowTarget.Repair)
        {
            if (trader.Kind == Contracts.Items.TraderKind.ScrollMerchant)
            {
                _hud.State.SkillMasterNpcNetworkId = trader.TraderNetworkId;
                _hud.State.Trader = null;
                _hud.State.ShowSkillMasterModal = true;
            }
            else
            {
                _openRepair();
            }

            return;
        }

        if (input.LeftClickPressed && hit.Target == TradeWindowTarget.Enhance)
        {
            _ = _openForge();
            return;
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        if (input.LeftClickPressed && hit.Target == TradeWindowTarget.SellMaterials)
        {
            if (_hud.State.TradeBasket.Sale.AddRawMaterials(bag, trader, _session.Items.Rules) == 0 && !_hud.State.TradeBasket.Sale.IsPending)
            {
                _hud.PushNotification(GameText.Get("trade_basket.no_materials"));
            }

            return;
        }

        long balance = trader.UsesDiamonds ? _session.LocalPlayerDiamonds : _session.LocalPlayerGold;
        string? toast = _window.Handle(hit, input.LeftClickPressed, input.LeftMouseDown, input.ShiftHeld, mouse, bag, trader, balance, _session.Trading);
        _hud.State.TradeDragSlot = _window.DraggedSlot;
        if (toast is not null)
        {
            _hud.PushNotification(toast);
        }
    }

    // CARBON_TRADE_PREVIEW=basket (screenshots): stages every sellable bag stack and the first two stock rows locally.
    // Visual only: nothing is sent until a button is pressed.
    private void StagePreview(TraderView trader, ReadOnlySpan<ItemSlot> bag)
    {
        if (_previewed || !_options.TradePreview)
        {
            return;
        }

        _previewed = true;
        TradeBasket basket = _hud.State.TradeBasket;
        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            _ = basket.Sale.AddFromBag(s, bag[s], trader, wholeStack: true);
        }

        _ = basket.Cart.AddFromStock(0, trader, 1);
        _ = basket.Cart.AddFromStock(1, trader, 3);
    }

    private bool TryFindNearest(Vector2 position, float reach, out ulong networkId)
    {
        networkId = 0UL;
        float best = reach * reach;
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            float d = Vector2.DistanceSquared(position, entity.Position);
            if (d <= best && _isTrader(in entity))
            {
                best = d;
                networkId = entity.NetworkId;
            }
        }

        return networkId != 0UL;
    }

    private bool IsNear(ulong traderNetworkId, float reach)
    {
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        Vector2 me = _session.LocalPlayerInterpolatedPosition;
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].NetworkId == traderNetworkId)
            {
                return Vector2.DistanceSquared(me, remotes[i].Position) <= reach * reach;
            }
        }

        return false;
    }
}
