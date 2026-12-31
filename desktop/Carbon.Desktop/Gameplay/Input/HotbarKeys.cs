// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Windows.PlayerTabs;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>The number keys: a hotbar slot, the hovered bag slot bound to it, or a creative catalog item put in it.</summary>
internal sealed class HotbarKeys(IWorldSession session, InventoryTab inventoryTab, HudUiState hudState)
{
    public void Handle(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (!hudState.IsCapturingText &&
            input.NumberSlotPressed is byte slotIdx)
        {
            if (!inventoryTab.TryTakeNumberKey(session, session, session.Bag, slotIdx, input.ShiftHeld, input.MouseScreenPosition, windowWidth,
                windowHeight))
            {
                if (hudState.BuildPalette.IsOpen)
                {
                    hudState.BuildPalette.Close();
                }

                session.Bag.SelectHotbarSlot(slotIdx);
                hudState.PressHotbarSlot(slotIdx);
            }
        }
    }
}
