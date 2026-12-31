// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Crafting.Gems;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>
/// The screenshot tool's <c>CARBON_FORGE_DRILL</c>: on the open gem tab it picks the next socket to drill and, for more than
/// no attempts, presses the chip and the button through the same clicks a player makes, so the server drills a real series
/// (ADR-197). The capture waits for the press to end, or for <c>CARBON_FORGE_DRILL_FRAMES</c> frames of it.
/// </summary>
internal sealed class ForgeDrillAutomation(IWorldInventoryView inventory, IWorldEconomyView economy, ForgeWindow window, AutomationOptions options)
{
    // The layout is centred, so any screen gives the same clicks as long as they are read against it.
    private const int Width = 1280;
    private const int Height = 720;

    // A button that has just changed what it does takes no press for a moment.
    private const int Pause = 45;
    private const int Settle = 20;
    private const int GiveUp = 900;

    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly int? _attempts = options.ForgeDrill;
    private int _picked;
    private int _sent;
    private int _done;
    private uint _serial;

    public void Step(int frame)
    {
        if (_attempts is not { } attempts || _done > 0)
        {
            return;
        }

        if (_picked == 0)
        {
            this.PickSocket(frame);
        }
        else if (frame >= _picked + Pause && _sent == 0)
        {
            this.Press(frame, attempts);
        }
        else if (_sent > 0 && this.Ended(frame))
        {
            _done = frame;
        }
    }

    public bool IsCaptureWaiting(int frame) => _attempts is not null && frame < GiveUp && (_done == 0 || frame < _done + Settle);

    // A number of frames captures the middle of the effect.
    private bool Ended(int frame) => options.ForgeDrillFrames > 0
        ? frame >= _sent + options.ForgeDrillFrames - Settle
        : economy.Forge.DrillResultSerial != _serial && !window.IsDrilling;

    private void PickSocket(int frame)
    {
        int target = window.IsOpen ? window.ResolveTargetSlot() : -1;
        if (target < 0)
        {
            return;
        }

        inventory.CopyInventorySlots(_slots);
        int socket = _slots[target].Sockets.Drilled;
        int count = inventory.Items.Rules.Gems.GetSocketCount(_slots[target].ItemId);
        if (socket >= count)
        {
            Console.WriteLine("[ForgeDrill] the piece has no socket left to drill");
            _done = frame;
            return;
        }

        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        _ = this.Click(SocketLayout.SocketRect(ox, oy, socket, count));
        _picked = frame;
    }

    private void Press(int frame, int attempts)
    {
        if (attempts == 0)
        {
            _done = frame;
            return;
        }

        int chip = AttemptChoice.Counts.IndexOf((byte)attempts);
        if (chip < 0)
        {
            Console.WriteLine($"[ForgeDrill] x{attempts} is no chip: 1, 10 or 100");
            _done = frame;
            return;
        }

        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        _serial = economy.Forge.DrillResultSerial;
        _ = this.Click(ForgeAnvilLayout.GetAttemptRect(ox, oy, chip));
        if (this.Click(ForgeAnvilLayout.GetSeriesButtonRect(ox, oy)))
        {
            _sent = frame;
        }
        else
        {
            _done = frame;
        }

        Console.WriteLine($"[ForgeDrill] x{attempts} {(_sent > 0 ? "sent" : "not sent")}");
    }

    private bool Click(RectangleF rect)
    {
        Vector2 centre = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
        if (window.Widget.Click(centre, Width, Height) is not { } request || !request.TrySend(economy.Forge))
        {
            return false;
        }

        window.Widget.Sent();
        return true;
    }
}
