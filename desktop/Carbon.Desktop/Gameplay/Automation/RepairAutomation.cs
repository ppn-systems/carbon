// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Windows.Stations;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>The screenshot tool's <c>CARBON_OPEN_REPAIR</c> and <c>CARBON_REPAIR_PREVIEW</c>.</summary>
/// <param name="inventory">What the hero wears and carries.</param>
/// <param name="economy">What the hero owns.</param>
/// <param name="window">The repair window.</param>
/// <param name="options">What the client does by itself.</param>
internal sealed class RepairAutomation(IWorldInventoryView inventory, IWorldEconomyView economy, RepairWindow window, AutomationOptions options)
{
    // Long enough for the window to have faded in before a screenshot is taken.
    private const int CaptureSettleFrames = 20;

    private int _openedFrame;

    /// <summary>Gets whether a screenshot should wait for the repair window (up to <paramref name="frame"/> 150).</summary>
    public bool IsCaptureWaiting(int frame) =>
        options.OpenRepair != RepairVenue.None && frame < (_openedFrame == 0 ? 150 : _openedFrame + CaptureSettleFrames);

    /// <summary>Takes the frame's step, before the repair window follows the server: opens it once the world is in.</summary>
    public void Step(int frame)
    {
        if (options.OpenRepair != RepairVenue.None && _openedFrame == 0 && frame >= 30)
        {
            _openedFrame = frame;
            window.Open(options.OpenRepair);
            this.StartPreview();
        }
    }

    // CARBON_REPAIR_PREVIEW=work|success[:seconds]: plays (or freezes) the animation on the selected item. Visual only.
    private void StartPreview()
    {
        if (options.RepairPreview is not string spec)
        {
            return;
        }

        string[] parts = spec.Split(':', 2);
        bool success = string.Equals(parts[0], "success", StringComparison.OrdinalIgnoreCase);
        float seconds = 0f;
        bool frozen = parts.Length == 2 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
        _ = window.State.Preview(inventory, economy, success, seconds, frozen);
        Console.WriteLine($"[RepairPreview] {(success ? "success" : "work")} {(frozen ? $"frozen at {seconds.ToString(CultureInfo.InvariantCulture)} s" : "playing")}");
    }
}
