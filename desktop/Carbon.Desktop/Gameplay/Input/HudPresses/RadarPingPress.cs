// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Input.WorldPresses;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A middle click or the ping button on the radar points at the tile shown there for the party (ADR-122).</summary>
internal sealed class RadarPingPress(IWorldSession session, HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.HudShown ||
            !hud.Elements.Minimap.TryGetMinimapTile(press.Input.MouseScreenPosition, press.Width, out int tileX, out int tileY))
        {
            return false;
        }

        _ = session.Parties.TryPing(tileX, tileY, press.Input.PingKind);
        return true;
    }
}
