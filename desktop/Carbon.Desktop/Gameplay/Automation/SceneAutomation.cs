// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Rifts;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>
/// The previews the screenshot tool asks of the world scene by environment variable: each feature's own class stages its
/// windows, and a capture waits for all of them.
/// </summary>
internal sealed class SceneAutomation(IWorldSession session, HudOverlayRenderer hud, TraderSearch traders, AutomationOptions options)
{
    private readonly ForgeAutomation _forge = new(hud.State.Windows, hud.ForgeWindow, options);
    private readonly ForgeSeriesAutomation _series = new(session, hud.ForgeWindow, options);
    private readonly ForgeDrillAutomation _drill = new(session, session, hud.ForgeWindow, options);
    private readonly TradeAutomation _trade = new(session, session, session.Trading, hud.TradeWindow, traders, options);
    private readonly FurnaceAutomation _furnace = new(session, session.Smelting, options);
    private readonly MailAutomation _mail = new(session, session, session.Mail, hud.MailWindow, options);
    private readonly RepairAutomation _repair = new(session, session, hud.RepairWindow, options);
    private readonly PlayerTradeCaptureAutomation _playerTrade = new(session, session, session, session.PlayerTrade, hud, options.PlayerTradeAuto, TimeProvider.System);
    private readonly RiftAutomation _rift = new(session, session.Rift, session, hud, options);

    /// <summary>Takes a living frame, after the windows have their contents.</summary>
    public void Step(int frame)
    {
        _forge.Step();
        _series.Step(frame);
        _drill.Step(frame);
        _trade.Step(frame);
        _furnace.Step(frame);
        _mail.Automate(frame);
        _repair.Step(frame);
        if (!hud.State.IsAlone)
        {
            _playerTrade.Step(frame, hud.PlayerTradeWindow.Held);
            _rift.Step(frame);
        }
    }

    /// <summary>Gets whether a capture still waits for one of the previews.</summary>
    public bool IsCaptureWaiting(int frame) =>
        _trade.IsCaptureWaiting(frame) || _repair.IsCaptureWaiting(frame) || _furnace.IsCaptureWaiting(frame) ||
        _playerTrade.IsCaptureWaiting(frame) || _rift.IsCaptureWaiting(frame) || _mail.IsCaptureWaiting(frame) ||
        _series.IsCaptureWaiting(frame) || _drill.IsCaptureWaiting(frame);
}
