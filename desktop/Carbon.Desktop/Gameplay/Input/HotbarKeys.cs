// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Windows.PlayerTabs;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>The number keys: a hotbar slot, the hovered bag slot bound to it, or a creative catalog item put in it.</summary>
internal sealed class HotbarKeys(IBagRequests bag, InventoryTab inventoryTab, HudUiState hudState)
{
    public void Handle(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (!hudState.IsCapturingText &&
            input.NumberSlotPressed is byte slotIdx)
        {
            if (!inventoryTab.TryTakeNumberKey(slotIdx, input.ShiftHeld, input.MouseScreenPosition, windowWidth,
                windowHeight))
            {
                if (hudState.BuildPalette.IsOpen)
                {
                    hudState.BuildPalette.Close();
                }

                bag.SelectHotbarSlot(slotIdx);
                hudState.PressHotbarSlot(slotIdx);
            }
        }
    }
}
