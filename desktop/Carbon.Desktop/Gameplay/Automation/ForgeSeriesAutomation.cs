// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>
/// The screenshot tool's <c>CARBON_FORGE_SERIES</c>: picks the chip of that many attempts on the open forge window and presses the button, through
/// the same clicks a player makes, so the server strikes a real series (ADR-197). The capture waits for its answer.
/// </summary>
internal sealed class ForgeSeriesAutomation(IWorldSession session, ForgeWindow window, AutomationOptions options)
{
    // The layout is centred, so any screen gives the same clicks as long as they are read against it.
    private const int Width = 1280;
    private const int Height = 720;
    private const int Settle = 20;
    private const int GiveUp = 900;

    private readonly byte _attempts = options.ForgeSeries;
    private uint _serial;
    private bool _sent;
    private int _done;

    public void Step(int frame)
    {
        if (_attempts == 0 || _done > 0)
        {
            return;
        }

        if (_sent)
        {
            if (session.Forge.ForgeResultSerial != _serial && !window.Vfx.IsActive)
            {
                _done = frame;
            }

            return;
        }

        if (!window.IsOpen || window.ResolveTargetSlot(session) < 0)
        {
            return;
        }

        int chip = AttemptChoice.Counts.IndexOf(_attempts);
        if (chip < 0)
        {
            Console.WriteLine($"[ForgeSeries] x{_attempts} is no chip: 1, 10 or 100");
            _done = frame;
            return;
        }

        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        _serial = session.Forge.ForgeResultSerial;
        this.Click(ForgeAnvilLayout.GetAttemptRect(ox, oy, chip));
        for (int press = 0; press < (options.ForgeSeriesAsk ? 1 : 2) && !_sent; press++)
        {
            this.Click(ForgeAnvilLayout.GetSeriesButtonRect(ox, oy));
        }

        if (!_sent)
        {
            _done = frame;
        }

        Console.WriteLine($"[ForgeSeries] x{_attempts} {(_sent ? "sent" : "not sent")}");
    }

    public bool IsCaptureWaiting(int frame) => _attempts != 0 && frame < GiveUp && (_done == 0 || frame < _done + Settle);

    private void Click(RectangleF rect)
    {
        Vector2 centre = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
        if (window.Widget.Click(centre, session, Width, Height) is { } request && request.TrySend(session.Forge))
        {
            window.Widget.Sent();
            _sent = true;
        }
    }
}
