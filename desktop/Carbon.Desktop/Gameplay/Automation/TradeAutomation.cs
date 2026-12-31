// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Items.Containers;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>The screenshot tool's <c>CARBON_OPEN_TRADER</c> and <c>CARBON_TRADE_PREVIEW</c>.</summary>
/// <param name="terrain">Where the hero stands.</param>
/// <param name="inventory">The bag sold from.</param>
/// <param name="trading">The trader session.</param>
/// <param name="window">The trader window.</param>
/// <param name="traders">Finds the nearest trader.</param>
/// <param name="options">What the client does by itself.</param>
internal sealed class TradeAutomation(IWorldTerrainView terrain, IWorldInventoryView inventory, ITraderSession trading, TradeWindow window, TraderSearch traders, AutomationOptions options)
{
    private bool _previewed;

    /// <summary>Gets whether a screenshot should wait for the trader window (up to <paramref name="frame"/> 150).</summary>
    public bool IsCaptureWaiting(int frame) => options.OpenTrader && trading.ActiveTrader is null && frame < 150;

    /// <summary>Takes the next step, once a frame after the window has followed the session.</summary>
    public void Step(int frame)
    {
        TraderView? active = trading.ActiveTrader;
        if (active is not null)
        {
            this.StagePreview(active);
        }
        else if (options.OpenTrader && frame >= 6 && frame % 10 == 6 &&
            traders.TryFindNearest(terrain.LocalPlayerInterpolatedPosition, InteractionReach.TalkPx + StationNpcReach.TraderSlackPx, out ulong nearest))
        {
            _ = trading.TryOpen(nearest);
        }
    }

    // Stages every sellable bag stack and the first two stock rows locally. Visual only: nothing is sent until a button
    // is pressed.
    private void StagePreview(TraderView trader)
    {
        if (_previewed || !options.TradePreview)
        {
            return;
        }

        _previewed = true;
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        TradeBasket basket = window.Basket;
        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            _ = basket.Sale.AddFromBag(s, bag[s], trader, wholeStack: true);
        }

        _ = basket.Cart.AddFromStock(0, trader, 1);
        _ = basket.Cart.AddFromStock(1, trader, 3);
    }
}
