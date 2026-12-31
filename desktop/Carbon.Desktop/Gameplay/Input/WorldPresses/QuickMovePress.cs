// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A right press on a hotbar slot quick-moves what is in it.</summary>
internal sealed class QuickMovePress(IWorldSession session, HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.HudShown ||
            !hud.Elements.Hotbar.TryHitTestHotbar(press.Input.MouseScreenPosition, press.Width, press.Height, out byte slot))
        {
            return false;
        }

        _ = session.Bag.TryQuickMoveInventorySlot(slot);
        return true;
    }
}
