// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>The number keys: a hotbar slot, the hovered bag slot bound to it, or a creative catalog item put in it.</summary>
internal sealed class HotbarKeys(IWorldSession session, InventoryTab inventoryTab, HudUiState hudState, InventoryInputController inventoryInput)
{
    public void Handle(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (!hudState.IsCapturingText &&
            input.NumberSlotPressed is byte slotIdx)
        {
            if (hudState.ShowPlayerModal &&
                hudState.ActivePlayerTab == PlayerModalTab.Inventory &&
                session.IsLocalPlayerCreative &&
                !hudState.CreativeCatalog.IsSurvivalTab &&
                inventoryTab.TryHitTestCreativeCatalogItem(session, input.MouseScreenPosition, windowWidth, windowHeight, out ushort catItemId, out int maxStack))
            {
                _ = session.TryCreativeSpawnItem(
                    catItemId,
                    (ushort)Math.Clamp(input.ShiftHeld ? maxStack : 1, 1, ushort.MaxValue),
                    slotIdx,
                    Carbon.Contracts.Items.CreativeInventoryOp.SetSlot);
            }
            else if (!inventoryInput.TryBindHoveredSlotToHotbar(slotIdx, input.MouseScreenPosition, windowWidth, windowHeight))
            {
                if (hudState.BuildPalette.IsOpen)
                {
                    hudState.BuildPalette.Close();
                }

                session.SelectHotbarSlot(slotIdx);
                hudState.PressHotbarSlot(slotIdx);
            }
        }
    }
}
