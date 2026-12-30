// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Singleplayer.Lan;
using Carbon.Desktop.Hud.Settings;
using Carbon.Primitives.Net;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>lan-menu</c>, <c>lan-ask</c> and <c>lan-open</c> (ADR-203): the Game Menu of a local world with its door shut, the
/// question it asks before opening, and the page of the open door. The addresses are documentation addresses.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class LanPreview(PreviewSeed seed) : MomentPreview(seed)
{
    private const int Width = 1280;
    private const int Height = 720;
    private readonly PreviewSeed _seed = seed;

    protected override bool TryStart()
    {
        _seed.Hud.State.IsOwnWorld = true;
        if (string.Equals(_seed.Name, "lan-open", StringComparison.Ordinal))
        {
            _seed.Hud.State.Lan = new LanStatus(
                LanDoorState.Open,
                ["minh", "lan_anh", "quoc_bao"],
                [new LanAddress(AddressOrigin.LocalNetwork, "192.0.2.24"), new LanAddress(AddressOrigin.Tailscale, "198.51.100.7")],
                57210);
            _seed.Hud.OpenSettings(SettingsPage.Lan);
            return true;
        }

        _seed.Hud.OpenSettings(SettingsPage.Menu);
        if (string.Equals(_seed.Name, "lan-ask", StringComparison.Ordinal))
        {
            (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Menu, Width, Height, isOwnWorld: true);
            _ = _seed.Hud.SettingsWindow.HandleSettingsClick(SettingsModalLayout.GetMenuLanRect(ox, oy).Center, Width, Height);
        }

        return true;
    }
}
