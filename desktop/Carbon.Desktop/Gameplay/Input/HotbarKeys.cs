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
        if (hudState.IsCapturingText)
        {
            return;
        }

        bool overCatalog = hudState.ShowPlayerModal &&
            hudState.ActivePlayerTab == PlayerModalTab.Inventory &&
            session.IsLocalPlayerCreative &&
            !hudState.CreativeCatalog.IsSurvivalTab;

        // Over the creative catalog, Shift with a number is a whole stack, not the skill of that number.
        if ((input.NumberSlotPressed ?? (overCatalog ? input.ShiftedNumberSlot : null)) is not byte slotIdx)
        {
            return;
        }

        if (overCatalog &&
            inventoryTab.TryHitTestCreativeCatalogItem(session, input.MouseScreenPosition, windowWidth, windowHeight, out ushort catItemId, out int maxStack))
        {
            _ = session.TryCreativeSpawnItem(
                catItemId,
                (ushort)Math.Clamp(input.ShiftHeld ? maxStack : 1, 1, ushort.MaxValue),
                slotIdx,
                Carbon.Contracts.Items.CreativeInventoryOp.SetSlot);
        }
        else if (input.NumberSlotPressed is not null &&
            !inventoryInput.TryBindHoveredSlotToHotbar(slotIdx, input.MouseScreenPosition, windowWidth, windowHeight))
        {
            if (hudState.BuildPalette.IsOpen)
            {
                hudState.BuildPalette.Close();
            }

            session.SelectHotbarSlot(slotIdx);
        }
    }
}
