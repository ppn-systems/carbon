// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Social;
using Carbon.App.Hud.Composition;
using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A middle click or the ping button on the radar points at the tile shown there for the party (ADR-122).</summary>
internal sealed class RadarPingPress(IPartySession parties, HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.HudShown ||
            !hud.Elements.Minimap.TryGetMinimapTile(press.Input.MouseScreenPosition, press.Width, out int tileX, out int tileY))
        {
            return false;
        }

        _ = parties.TryPing(tileX, tileY, press.Input.PingKind);
        return true;
    }
}
