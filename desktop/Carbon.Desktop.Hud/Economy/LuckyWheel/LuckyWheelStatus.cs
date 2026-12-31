// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Hud.Economy.LuckyWheel;

/// <summary>The line under the wheel: a refusal, that the wheel turns, or what was won.</summary>
internal sealed class LuckyWheelStatus
{
    private readonly CachedText _text = new();

    /// <summary>Gets the line and its colour; empty while there is nothing to report.</summary>
    public (string Text, ColorRgba Color) Resolve(IWorldInventoryView inventory, LuckyWheelTable table, LuckyWheelSpin spin, bool pending)
    {
        if (spin.FlashingError != LuckyWheelError.None)
        {
            string refusal = spin.FlashingError switch
            {
                _ when spin.TooFast => GameText.Get("net.rate_limited"),
                LuckyWheelError.InsufficientTickets => _text.Format("lucky_wheel.err_insufficient_tickets", new TextArg("cost", Math.Max(1, spin.ErrorContextValue))),
                LuckyWheelError.InventoryFull => _text.Format("lucky_wheel.err_inventory_full", new TextArg("slots", Math.Max(1, spin.ErrorContextValue))),
                LuckyWheelError.BagFrozen => GameText.Get("lucky_wheel.err_bag_frozen"),
                LuckyWheelError.OutOfRange => GameText.Get("lucky_wheel.err_out_of_range"),
                LuckyWheelError.WalletCapReached => GameText.Get("lucky_wheel.err_wallet_cap"),
                LuckyWheelError.None or LuckyWheelError.InvalidRequest or LuckyWheelError.NotConfigured or _ => GameText.Get("lucky_wheel.err_generic"),
            };
            return (refusal, UiPalette.DangerText);
        }

        if (spin.IsSpinning)
        {
            return (GameText.Get("lucky_wheel.status_spinning"), UiPalette.GoldText);
        }

        if (pending)
        {
            return (GameText.Get("lucky_wheel.status_pending"), UiPalette.DiamondText);
        }

        if (spin.Wedges.Length == 1 && spin.Wedges[0] < table.Wedges.Length)
        {
            LuckyWheelWedge won = table.Wedges[spin.Wedges[0]];
            string line = _text.Format(
                "lucky_wheel.status_won_one",
                new TextArg("prize", LuckyWheelPrize.Name(inventory, won)),
                new TextArg("amount", won.Amount));
            return (line, ItemRarityColors.GetTitle(LuckyWheelPrize.Rarity(inventory.Items.Rules, won)));
        }

        return spin.Wedges.Length > 1
            ? (_text.Format("lucky_wheel.status_won_multi", new TextArg("count", spin.Wedges.Length)), UiPalette.GoldText)
            : (string.Empty, UiPalette.TextMuted);
    }
}
