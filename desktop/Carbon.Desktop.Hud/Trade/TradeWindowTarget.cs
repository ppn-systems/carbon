// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Trade;

/// <summary>What the cursor is over in the trader window (ADR-025 D18).</summary>
public enum TradeWindowTarget : byte
{
    /// <summary>Nothing interactive.</summary>
    None = 0,

    /// <summary>A stock row (<see cref="TradeWindowHit.Index"/> = stock slot).</summary>
    Stock,

    /// <summary>An occupied bag cell (<see cref="TradeWindowHit.Index"/> = bag slot).</summary>
    Bag,

    /// <summary>The "To sell" card (a drop target for dragged bag items).</summary>
    SellArea,

    /// <summary>The cart card.</summary>
    BuyArea,

    /// <summary>The − of a basket line (<see cref="TradeWindowHit.Index"/> = line).</summary>
    SellMinus,

    /// <summary>The + of a basket line.</summary>
    SellPlus,

    /// <summary>The − of a cart line.</summary>
    BuyMinus,

    /// <summary>The + of a cart line.</summary>
    BuyPlus,

    /// <summary>The Sell button.</summary>
    SellButton,

    /// <summary>The Buy button.</summary>
    BuyButton,

    /// <summary>The basket's Clear button.</summary>
    ClearSell,

    /// <summary>The cart's Clear button.</summary>
    ClearBuy,

    /// <summary>The blacksmith's Repair button (opens the repair window, ADR-028).</summary>
    Repair,

    /// <summary>The blacksmith's Enhance button (hands off to the forge window, ADR-024).</summary>
    Enhance,

    /// <summary>The trader stock list scroll-up button.</summary>
    StockScrollUp,

    /// <summary>The trader stock list scroll-down button.</summary>
    StockScrollDown,

    /// <summary>Shows the basket lines above.</summary>
    SellScrollUp,

    /// <summary>Shows the basket lines below.</summary>
    SellScrollDown,

    /// <summary>Shows the cart lines above.</summary>
    BuyScrollUp,

    /// <summary>Shows the cart lines below.</summary>
    BuyScrollDown,

    /// <summary>Stages every raw material outside the hotbar.</summary>
    SellMaterials,
}
