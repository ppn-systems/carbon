// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Composition;
using Carbon.Items.Catalog;
using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Items.Containers;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary><c>sale_warning</c> stages the bag in the open trader window, so an enhanced piece shows its warning; nothing is sold.</summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class SaleWarningCaptureDriver(CaptureSetup setup) : StagedWindowDriver(setup.Automation.CaptureModal == "sale_warning")
{
    private readonly IWorldSession _session = setup.Session;
    private readonly HudOverlayRenderer _hud = setup.Hud;
    private bool _staged;

    protected override void TakeStep(in CaptureFrame view)
    {
        if (_hud.TradeWindow.Content is not TraderView trader)
        {
            return;
        }

        if (!_staged)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            _session.CopyInventorySlots(bag);
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                _ = _hud.TradeWindow.Basket.Sale.AddFromBag(i, bag[i], trader, wholeStack: true);
            }

            _staged = true;
            return;
        }

        Console.WriteLine($"[Subject] sale warning framed: {_hud.TradeWindow.Basket.Sale.Lines.Count} lines");
        this.Ready = true;
    }
}
