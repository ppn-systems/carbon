// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Inventory;
using Carbon.App.Hud.Inventory.Bags;
using Carbon.App.Hud.Windows.PlayerTabs;

namespace Carbon.App.Hud.Windows.Storage;

/// <summary>The bag's signs: to the character sheet or the skills, quick stack and sort.</summary>
internal sealed class BagButtonClicks(InventoryTab tab, BagDrag bag, BagRequests requests, ToastFeedWidget toasts)
{
    /// <summary>Takes a left press on one of the buttons; returns whether it was on one.</summary>
    public bool TryHandle(IWorldInventoryView inventory, IBagRequests bagFeature, IChestSession storage,
        in HudWindowInput input)
    {
        if (!input.LeftPressed)
        {
            return false;
        }

        if (this.IsOn(InventoryButton.Potentials, in input))
        {
            this.Turn(PlayerModalTab.Character);
        }
        else if (this.IsOn(InventoryButton.Skills, in input))
        {
            if (tab.Window!.HasAccessibleClassSkills())
            {
                this.Turn(PlayerModalTab.Skills);
            }
            else
            {
                toasts.Push(GameText.Get("notice.skills_need_class"), NoticeTone.Warning);
            }
        }
        else if (this.IsOn(InventoryButton.Sort, in input))
        {
            bag.PutDown();
            _ = bagFeature.TrySortInventory();
        }
        else if (this.IsOn(InventoryButton.QuickStack, in input))
        {
            bag.PutDown();
            requests.QuickStack(inventory, storage);
        }
        else
        {
            return false;
        }

        return true;
    }

    private bool IsOn(InventoryButton button, in HudWindowInput input) =>
        tab.Widget.TryHitTestButton(button, input.Mouse, input.ViewportWidth, input.ViewportHeight);

    private void Turn(PlayerModalTab page)
    {
        bag.PutDown();
        tab.Window!.ReturnToInventoryOnClose = true;
        tab.Window!.ActiveTab = page;
    }
}
