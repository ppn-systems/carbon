// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Windows;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>
/// The screenshot tool's <c>CARBON_FORGE_SERIES</c>: picks a chip on the open forge window and presses the button, through
/// the same clicks a player makes, so the server strikes a real series (ADR-197). The capture waits for its answer.
/// </summary>
internal sealed class ForgeSeriesAutomation(IWorldSession session, ForgeWindow window, AutomationOptions options)
{
    // The layout is centred, so any screen gives the same clicks as long as they are read against it.
    private const int Width = 1280;
    private const int Height = 720;
    private const int Settle = 20;
    private const int GiveUp = 900;

    private readonly string? _spec = options.ForgeSeries;
    private uint _serial;
    private bool _sent;
    private int _done;

    public void Step(int frame)
    {
        if (_spec is not string spec)
        {
            return;
        }

        if (_done > 0)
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

        string[] parts = spec.Split(':', 2, StringSplitOptions.TrimEntries);
        int chip = AttemptChoice.Counts.IndexOf(byte.Parse(parts[0], CultureInfo.InvariantCulture));
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        _serial = session.Forge.ForgeResultSerial;
        this.Click(EnhanceLayout.GetAttemptRect(ox, oy, Math.Max(0, chip)));
        bool ask = parts.Length == 2 && parts[1] == "ask";
        for (int press = 0; press < (ask ? 1 : 2) && !_sent; press++)
        {
            this.Click(EnhanceLayout.GetButtonRect(ox, oy));
        }

        if (!_sent)
        {
            _done = frame;
        }

        Console.WriteLine($"[ForgeSeries] {spec} {(_sent ? "sent" : "not sent")}");
    }

    public bool IsCaptureWaiting(int frame) => _spec is not null && frame < GiveUp && (_done == 0 || frame < _done + Settle);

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
