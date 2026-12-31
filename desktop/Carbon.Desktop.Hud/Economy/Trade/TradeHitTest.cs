// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>Finds what the pointer is over in the trader window.</summary>
internal static class TradeHitTest
{
    public static TradeWindowHit At(Vector2 mouse, in TradeModalLayout layout, TraderView trader, TradeBasket basket, IWorldInventoryView inventory)
    {
        ArgumentNullException.ThrowIfNull(trader);
        ArgumentNullException.ThrowIfNull(basket);
        ArgumentNullException.ThrowIfNull(inventory);
        bool sells = TradeWindowRules.BuysFromPlayers(trader);
        if (TradeWindowRules.ShowsRepair(trader) && layout.Repair(trader.CanRepair).Contains(mouse))
        {
            return new TradeWindowHit(TradeWindowTarget.Repair);
        }

        if (trader.CanRepair && layout.Enhance.Contains(mouse))
        {
            return new TradeWindowHit(TradeWindowTarget.Enhance);
        }

        if (layout.Buy.Contains(mouse))
        {
            return new TradeWindowHit(TradeWindowTarget.BuyButton);
        }

        if (layout.ClearBuy.Contains(mouse))
        {
            return new TradeWindowHit(TradeWindowTarget.ClearBuy);
        }

        for (int i = 0; i < layout.StockRows; i++)
        {
            RectangleF row = layout.StockRow(i);
            if (row.Contains(mouse))
            {
                int stock = layout.FirstStock + i;
                RectangleF stepper = TradeModalLayout.StockStepper(in row);
                return !stepper.Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.Stock, stock)
                    : mouse.X < stepper.X + stepper.Height ? new TradeWindowHit(TradeWindowTarget.BuyMinus, stock)
                    : mouse.X >= stepper.Right - stepper.Height ? new TradeWindowHit(TradeWindowTarget.BuyPlus, stock)
                    : new TradeWindowHit(TradeWindowTarget.BuyArea);
            }
        }

        if (sells && TryHitSale(mouse, in layout, out TradeWindowHit sale))
        {
            return sale;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        if (layout.Bag.TryHit(mouse, out int bagSlot) && !slots[bagSlot].IsEmpty)
        {
            return new TradeWindowHit(TradeWindowTarget.Bag, bagSlot);
        }

        return sells && layout.Sale.Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.SellArea)
            : layout.Goods.Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.BuyArea)
            : TradeWindowHit.None;
    }

    // The card of the sale: its two buttons, the raw materials chip and the steppers of the chosen stacks.
    private static bool TryHitSale(Vector2 mouse, in TradeModalLayout layout, out TradeWindowHit hit)
    {
        hit = layout.Sell.Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.SellButton)
            : layout.ClearSale.Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.ClearSell)
            : layout.Materials.Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.SellMaterials)
            : TradeWindowHit.None;
        for (int i = 0; hit.Target == TradeWindowTarget.None && i < layout.SaleRows; i++)
        {
            RectangleF row = layout.SaleRow(i);
            RectangleF stepper = TradeModalLayout.SaleStepper(in row);
            if (stepper.Contains(mouse))
            {
                hit = mouse.X < stepper.X + stepper.Height ? new TradeWindowHit(TradeWindowTarget.SellMinus, layout.FirstSale + i)
                    : mouse.X >= stepper.Right - stepper.Height ? new TradeWindowHit(TradeWindowTarget.SellPlus, layout.FirstSale + i)
                    : new TradeWindowHit(TradeWindowTarget.SellArea);
            }
        }

        return hit.Target != TradeWindowTarget.None;
    }
}
