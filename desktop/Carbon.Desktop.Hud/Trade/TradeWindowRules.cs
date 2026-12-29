// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Trade;

/// <summary>What the trader window shows and enables. Drawing, hit testing and keyboard focus ask the same questions.</summary>
internal static class TradeWindowRules
{
    /// <summary>Gets whether the window has a sell side; the wandering trader has no kind and only sells.</summary>
    public static bool BuysFromPlayers(TraderView trader) => trader.Kind is not (TraderKind.None or TraderKind.Innkeeper);

    public static bool ShowsRepair(TraderView trader) => trader.CanRepair || trader.Kind == TraderKind.ScrollMerchant;

    public static bool IsSoldOut(TraderView trader, TradeBasket basket, int stockIndex) => trader.Offers[stockIndex].Remaining - basket.Cart.InCartAt(stockIndex) <= 0;

    public static bool IsBagSlotActive(TraderView trader, TradeBasket basket, in ItemSlot slot, int bagSlot) =>
        !slot.IsEmpty && trader.SellPriceOf(slot.ItemId) > 0 && slot.Quantity > basket.Sale.ReservedAt(bagSlot);

    public static bool CanClear(int lines) => lines > 0;

    public static bool CanAddMaterials(TradeBasket basket) => !basket.Sale.IsPending;

    public static bool CanCommit(int lines, bool isPending, bool isBuy, long total, long balance) =>
        lines > 0 && !isPending && (!isBuy || total <= balance);
}
