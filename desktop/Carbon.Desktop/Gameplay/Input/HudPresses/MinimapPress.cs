// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Gameplay.Input.WorldPresses;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A click on the radar opens the world map.</summary>
internal sealed class MinimapPress(HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.HudShown || !hud.Elements.Minimap.TryHitTestMinimap(press.Input.MouseScreenPosition, press.Width))
        {
            return false;
        }

        hud.Input.OpenWorldMapModal();
        return true;
    }
}
