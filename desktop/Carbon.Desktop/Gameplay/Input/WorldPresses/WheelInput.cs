// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>Who a wheel turn belongs to: the window on top, else the chat panel, else the minimap, else the hotbar.</summary>
internal sealed class WheelInput(IWorldInventoryView inventory, IBagRequests bag, HudOverlayRenderer hud)
{
    public void Handle(int notches, Vector2 mouse, int windowWidth, int windowHeight)
    {
        if (notches == 0)
        {
            return;
        }

        HudWindowInput over = new(mouse, windowWidth, windowHeight);
        if (hud.Input.DeliverWheel(in over, notches))
        {
            // The window on top used the wheel.
        }
        else if (hud.Elements.Chat.HandleChatScroll(notches, mouse, windowWidth, windowHeight))
        {
            // The wheel over the chat panel scrolls its history (ADR-058).
        }
        else if (hud.Elements.Minimap.TryZoomMinimap(mouse, -notches, windowWidth))
        {
            // The wheel over the minimap zooms it instead of cycling the hotbar.
        }
        else if (!hud.State.Windows.HasOpen && !hud.State.BuildPalette.IsOpen)
        {
            int nextSlot = (((inventory.SelectedHotbarSlot + notches) % 9) + 9) % 9;
            bag.SelectHotbarSlot((byte)nextSlot);
        }
    }
}
