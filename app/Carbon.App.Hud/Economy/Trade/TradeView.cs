// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Economy.Trading;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Economy.Trade;

/// <summary>What the parts of the trader window draw from in one frame.</summary>
internal readonly record struct TradeView(
    TradeModalLayout Layout,
    TraderView Trader,
    TradeBasket Basket,
    long Balance,
    Vector2? Mouse,
    bool PointerDown)
{
    public bool Sells => TradeWindowRules.BuysFromPlayers(this.Trader);

    public bool Over(in RectangleF rect) => this.Mouse is { } point && rect.Contains(point);
}
