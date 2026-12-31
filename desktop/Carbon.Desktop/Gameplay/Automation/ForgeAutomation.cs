// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Windows.Stations;

namespace Carbon.Desktop.Gameplay.Automation;

/// <summary>
/// The screenshot tool's <c>CARBON_FORGE_PREVIEW</c>: opens the forge window and freezes its animation on one outcome.
/// Visual only: no request is sent, so it cannot change any item. With it or <c>CARBON_ENCHANT_PREVIEW</c> the window
/// stands away from a station.
/// </summary>
internal sealed class ForgeAutomation
{
    private readonly HudWindowRegistry _windows;
    private readonly ForgeWindow _window;
    private string? _preview;

    public ForgeAutomation(HudWindowRegistry windows, ForgeWindow window, AutomationOptions options)
    {
        _windows = windows;
        _window = window;
        _preview = options.ForgePreview;
        window.IsPreview = options.ForgePreview is not null || options.EnchantPreview is not null;
    }

    /// <summary>Stages the preview on the first call.</summary>
    public void Step()
    {
        if (_preview is not string spec)
        {
            return;
        }

        _preview = null;
        string[] parts = spec.Split(':', 2, StringSplitOptions.TrimEntries);
        EnhancementOutcome outcome = parts[0].ToUpperInvariant() switch
        {
            "SUCCESS" => EnhancementOutcome.Success,
            "NOCHANGE" => EnhancementOutcome.NoChange,
            "DOWNGRADE" => EnhancementOutcome.Downgrade,
            "DESTROYED" => EnhancementOutcome.Destroyed,
            _ => EnhancementOutcome.None,
        };
        float seconds = 0f;
        bool frozen = parts.Length == 2 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
        _windows.Open(_window);
        _window.Vfx.Preview(outcome, seconds, frozen);
        Console.WriteLine($"[ForgePreview] {outcome} {(frozen ? $"frozen at {seconds.ToString(CultureInfo.InvariantCulture)} s" : "playing")}");
    }
}
