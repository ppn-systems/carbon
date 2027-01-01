// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Composition;
using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A click on a hotbar slot selects it.</summary>
internal sealed class HotbarPress(IBagRequests bag, HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.HudShown ||
            !hud.Elements.Hotbar.TryHitTestHotbar(press.Input.MouseScreenPosition, press.Width, press.Height, out byte slot))
        {
            return false;
        }

        bag.SelectHotbarSlot(slot);
        hud.State.PressHotbarSlot(slot);
        return true;
    }
}
