// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Input.WorldPresses;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A click on a hotbar slot selects it.</summary>
internal sealed class HotbarPress(IWorldSession session, HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.HudShown ||
            !hud.Elements.Hotbar.TryHitTestHotbar(press.Input.MouseScreenPosition, press.Width, press.Height, out byte slot))
        {
            return false;
        }

        session.Bag.SelectHotbarSlot(slot);
        hud.State.PressHotbarSlot(slot);
        return true;
    }
}
