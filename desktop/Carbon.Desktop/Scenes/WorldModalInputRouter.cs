// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Windows;
using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Configuration.Modding;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Input;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Settings;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Routes modal mouse/scroll/drop inputs for <see cref="WorldGameplayScene"/> across Settings, Inventory, Character,
/// Skills, Crafting, and Forge Anvil modals (SRP).
/// </summary>
internal sealed class WorldModalInputRouter(
    IWorldSession session,
    HudOverlayRenderer hud,
    HudUiState hudState,
    InventoryInputController inventoryInput,
    DesktopOptions options,
    MenuFlow flow,
    Action<int> applyZoomPreset,
    Action<Task> startPendingLogout)
{
    public void HandleWorldMapModalInput(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (hudState.IsWorldMapInputCapturingText && input.ConfirmPressed)
        {
            hud.WorldMapWindow.ConfirmWorldMapPinName();
        }

        if ((input.MiddleClickPressed || input.PingPressed) &&
            hud.WorldMapWindow.TryGetTileAt(input.MouseScreenPosition, windowWidth, windowHeight, out int pingX, out int pingY))
        {
            _ = session.Parties.TryPing(pingX, pingY, input.PingKind);
        }

        _ = hud.WorldMapWindow.HandleWorldMapInput(
            session,
            input.MouseScreenPosition,
            input.LeftClickPressed,
            input.LeftMouseDown,
            input.RightClickPressed,
            windowWidth,
            windowHeight);
    }

    /// <summary>Gives the window on top its clicks, the held pointer, Enter and Tab.</summary>
    public void HandleWindowInput(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        HudPointer pointer = this.Pointer(input.MouseScreenPosition, windowWidth, windowHeight, input.ShiftHeld);
        if (input.ChatTabPressed && hud.Input.TextField is not null)
        {
            hud.Input.CycleTextFields();
        }

        if (input.ConfirmPressed)
        {
            hud.Input.DeliverConfirm(in pointer);
        }

        if (input.LeftClickPressed)
        {
            _ = hud.Input.DeliverClick(in pointer);
        }
        else if (input.LeftMouseDown)
        {
            hud.Input.DeliverDrag(in pointer);
        }

        if (input.RightClickPressed)
        {
            HudPointer right = pointer with { Button = HudMouseButton.Right };
            _ = hud.Input.DeliverClick(in right);
        }
    }

    private HudPointer Pointer(Vector2 mouse, int windowWidth, int windowHeight, bool shift = false) =>
        new(session, session, session.Trading, session.Social, mouse, windowWidth, windowHeight, shift);

    /// <summary>Saves the pack choices once the pause menu no longer shows its mods page, whichever way it was left.</summary>
    public void SaveModChoicesOnLeave(bool leavingWorld = false)
    {
        if (hud.ModSettings.IsDirty && (leavingWorld || !(hudState.ShowSettingsModal && hud.SettingsWindow.Widget.CurrentPage == SettingsPage.Mods)))
        {
            this.SaveModChoices();
        }
    }

    private void SaveModChoices()
    {
        if (options.ResolveEffectiveModsDirectory() is { Length: > 0 } modsDir)
        {
            try
            {
                ModToggleStore.Save(modsDir, hud.ModSettings.BuildToggleDocument());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"[Mods] Could not write the pack choices: {ex.Message}");
                hud.PushNotification(GameText.Get("settings.mods_save_failed"), NoticeTone.Warning);
                hud.ModSettings.Load(modsDir, session.ServerModAssets?.ServerMods ?? [], session.IsConnected);
                return;
            }
        }

        hud.ModSettings.MarkSaved();
        flow.ReloadLocalModAssets();
    }

    public void HandleSettingsModalClick(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (!input.LeftClickPressed)
        {
            return;
        }

        Vector2 mouseScreen = input.MouseScreenPosition;
        if (!hud.Input.IsPointInActiveModal(mouseScreen, windowWidth, windowHeight))
        {
            hudState.ShowSettingsModal = false;
            return;
        }

        this.Apply(hud.SettingsWindow.HandleSettingsClick(mouseScreen, windowWidth, windowHeight));
    }

    /// <summary>Gives the Mods page of the pause menu its keys.</summary>
    public void HandleModsPageKeys(IInputState input, int windowWidth, int windowHeight) =>
        this.Apply(hud.SettingsWindow.UpdateModsPage(input, windowWidth, windowHeight));

    private void Apply(SettingsModalAction act)
    {
        if (act == SettingsModalAction.Resume)
        {
            hudState.ShowSettingsModal = false;
        }
        else if (act == SettingsModalAction.LeaveRun)
        {
            _ = session.Rift.IsRunning
                ? session.TrySendRiftCommand(RiftAction.Leave, 0UL, 0)
                : session.TrySendTowerCommand(TowerAction.Leave, 0UL, 0);
            hudState.ShowSettingsModal = false;
        }
        else if (act == SettingsModalAction.ReturnToTitle)
        {
            startPendingLogout(flow.ReturnToTitleAsync());
        }
        else if (act == SettingsModalAction.SignOut)
        {
            startPendingLogout(flow.SignOutAsync());
        }
        else if (act == SettingsModalAction.ZoomChanged && !options.MacroView)
        {
            applyZoomPreset(hud.Settings.CameraZoomPreset);
        }
        else if (act == SettingsModalAction.ModsChanged)
        {
            this.SaveModChoices();
        }
        else if (act == SettingsModalAction.LockedGameModeAttempt)
        {
            hud.PushNotification(GameText.Get("settings.gamemode_requires_cheats"), NoticeTone.Warning);
        }
        else if (act == SettingsModalAction.ToggleLocalGameMode && flow.IsSingleplayer && hudState.LocalCheatsEnabled)
        {
            Carbon.Contracts.Common.GameMode nextMode = session.IsLocalPlayerCreative
                ? Carbon.Contracts.Common.GameMode.Survival
                : Carbon.Contracts.Common.GameMode.Creative;
            if (flow.LocalWorld.TrySetGameMode(nextMode))
            {
                hud.PushNotification(
                    GameText.Get(nextMode == Carbon.Contracts.Common.GameMode.Creative
                        ? "settings.gamemode_switched_creative"
                        : "settings.gamemode_switched_survival"),
                    NoticeTone.Info);
            }
        }
        else if (act == SettingsModalAction.ToggleLocalCheats && flow.IsSingleplayer && flow.ActiveLocalWorld is { } activeWorld)
        {
            bool nextCheats = !hudState.LocalCheatsEnabled;
            if (!flow.LocalWorld.TrySetCheatsEnabled(nextCheats))
            {
                return;
            }

            if (!nextCheats && activeWorld.DefaultGameMode == Carbon.Contracts.Common.GameMode.Survival)
            {
                _ = flow.LocalWorld.TrySetGameMode(Carbon.Contracts.Common.GameMode.Survival);
            }

            try
            {
                LocalWorldEntry updated = flow.Worlds.Update(activeWorld.Id, activeWorld.Name, nextCheats);
                flow.ActiveLocalWorld = updated;
                hudState.LocalCheatsEnabled = updated.AllowCheats;
                hudState.LocalCheatsUsed = updated.CheatsUsed;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The running world has the change already; only the file is behind.
                Console.Error.WriteLine($"[Worlds] Could not write the world: {ex.Message}");
                hud.PushNotification(GameText.Get("singleplayer.status.save_failed"), NoticeTone.Warning);
                hudState.LocalCheatsEnabled = nextCheats;
                hudState.LocalCheatsUsed |= nextCheats;
            }
            hud.PushNotification(
                GameText.Get(nextCheats ? "settings.local_cheats_enabled" : "settings.local_cheats_disabled"),
                NoticeTone.Info);
        }
    }

    public void HandleScrollWheel(int scrollSlotDelta, Vector2 mouseScreenPosition, int windowWidth, int windowHeight)
    {
        if (scrollSlotDelta == 0)
        {
            return;
        }

        if (hud.InventoryDialog.IsOpen)
        {
            hud.InventoryDialog.Adjust(-scrollSlotDelta);
        }
        else if (this.WindowTookWheel(scrollSlotDelta, mouseScreenPosition, windowWidth, windowHeight))
        {
            // The window on top used the wheel.
        }
        else if (hud.ChatPanel.HandleChatScroll(scrollSlotDelta, mouseScreenPosition, windowWidth, windowHeight))
        {
            // The wheel over the chat panel scrolls its history (ADR-058).
        }
        else if (hud.MinimapPanel.TryZoomMinimap(mouseScreenPosition, -scrollSlotDelta, windowWidth))
        {
            // The wheel over the minimap zooms it instead of cycling the hotbar.
        }
        else if (!hudState.HasActiveModal && !hudState.BuildPalette.IsOpen)
        {
            int nextSlot = (((session.SelectedHotbarSlot + scrollSlotDelta) % 9) + 9) % 9;
            session.SelectHotbarSlot((byte)nextSlot);
        }
    }

    public void HandlePlayerModalInput(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (hud.InventoryDialog.IsOpen && hudState.ActivePlayerTab == PlayerModalTab.Inventory)
        {
            inventoryInput.HandleTabInput(in input, windowWidth, windowHeight);
            hudState.CarriedInventorySlot = inventoryInput.CarriedSlot;
            return;
        }

        Vector2 mouseScreen = input.MouseScreenPosition;
        if (hudState.ActivePlayerTab == PlayerModalTab.Inventory)
        {
            if (session.IsLocalPlayerCreative && this.TryHandleCreativeInventoryInput(in input, mouseScreen, windowWidth, windowHeight))
            {
                return;
            }

            if (input.LeftClickPressed &&
                hud.InventoryTab.TryHitTestInventoryCharacterDetailsButton(mouseScreen, windowWidth, windowHeight))
            {
                inventoryInput.ResetDragState();
                hudState.ReturnToInventoryOnClose = true;
                hudState.ActivePlayerTab = PlayerModalTab.Character;
            }
            else if (input.LeftClickPressed &&
                     hud.InventoryTab.TryHitTestInventorySkillsButton(mouseScreen, windowWidth, windowHeight))
            {
                if (hudState.HasAccessibleClassSkills(session))
                {
                    inventoryInput.ResetDragState();
                    hudState.ReturnToInventoryOnClose = true;
                    hudState.ActivePlayerTab = PlayerModalTab.Skills;
                }
                else
                {
                    hud.PushNotification(Abstractions.Localization.GameText.Get("notice.skills_need_class"), NoticeTone.Warning);
                }
            }
            else if (input.LeftClickPressed &&
                     hud.InventoryTab.TryHitTestInventorySortButton(mouseScreen, windowWidth, windowHeight))
            {
                inventoryInput.ResetDragState();
                _ = session.TrySortInventory();
            }
            else if (input.LeftClickPressed &&
                     hud.InventoryTab.TryHitTestInventoryQuickStackButton(mouseScreen, windowWidth, windowHeight))
            {
                inventoryInput.ResetDragState();
                inventoryInput.RequestQuickStack();
            }
            else
            {
                inventoryInput.HandleTabInput(in input, windowWidth, windowHeight);
            }
        }
        else
        {
            this.HandleWindowInput(in input, windowWidth, windowHeight);
        }

        hudState.CarriedInventorySlot = inventoryInput.CarriedSlot;
    }

    private bool WindowTookWheel(int notches, Vector2 mouse, int windowWidth, int windowHeight)
    {
        HudPointer pointer = this.Pointer(mouse, windowWidth, windowHeight);
        return hud.Input.DeliverWheel(in pointer, notches);
    }

    public void HandleCarriedDrop(in DesktopInputFrame input)
    {
        if (!input.DropItemPressed || hudState.IsCapturingText || !hudState.ShowPlayerModal || inventoryInput.CarriedSlot < 0 || hud.InventoryDialog.IsOpen)
        {
            return;
        }

        _ = inventoryInput.RequestDrop(inventoryInput.CarriedSlot, 1);
        Span<ItemSlot> afterDrop = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(afterDrop);
        if (inventoryInput.CarriedSlot >= afterDrop.Length || afterDrop[inventoryInput.CarriedSlot].Quantity <= 1)
        {
            inventoryInput.ResetDragState();
        }
    }

    private bool TryHandleCreativeInventoryInput(
        in DesktopInputFrame input,
        Vector2 mouseScreen,
        int windowWidth,
        int windowHeight)
    {
        if (hud.InventoryTab.TryScrubCreativeScrollbar(mouseScreen, windowWidth, windowHeight, input.LeftClickPressed, input.LeftMouseDown))
        {
            return true;
        }

        if (input.LeftClickPressed &&
            hud.InventoryTab.TryHitTestCreativeCategoryTab(mouseScreen, windowWidth, windowHeight, out int tabIndex))
        {
            Carbon.Desktop.Hud.Inventory.CreativeCatalogCategory nextTab = (Carbon.Desktop.Hud.Inventory.CreativeCatalogCategory)tabIndex;
            hudState.CreativeCatalog.ActiveCategory = nextTab;
            hudState.CreativeCatalog.ScrollRow = 0;
            hudState.CreativeCatalog.SearchInput.IsFocused = nextTab == Carbon.Desktop.Hud.Inventory.CreativeCatalogCategory.All;
            return true;
        }

        if (input.LeftClickPressed &&
            hud.InventoryTab.TryHitTestCreativeTrashButton(mouseScreen, windowWidth, windowHeight))
        {
            if (inventoryInput.CarriedSlot >= 0)
            {
                ushort slot = (ushort)inventoryInput.CarriedSlot;
                inventoryInput.ResetDragState();
                inventoryInput.RequestDestroy(slot);
            }
            else if (hudState.CreativeCatalog.CarriedItemId != 0)
            {
                hudState.CreativeCatalog.ClearCarried();
            }
            else if (input.ShiftHeld)
            {
                inventoryInput.RequestClearBag();
            }

            return true;
        }

        if (hudState.CreativeCatalog.IsSurvivalTab)
        {
            if (hudState.CreativeCatalog.CarriedItemId != 0)
            {
                if (input.LeftClickPressed)
                {
                    if (hud.InventoryTab.TryHitTestInventorySlot(mouseScreen, windowWidth, windowHeight, out ushort targetSlot))
                    {
                        _ = session.TryCreativeSpawnItem(
                            hudState.CreativeCatalog.CarriedItemId,
                            hudState.CreativeCatalog.CarriedQuantity,
                            targetSlot,
                            Carbon.Contracts.Items.CreativeInventoryOp.SetSlot);
                        if (!input.ShiftHeld)
                        {
                            hudState.CreativeCatalog.ClearCarried();
                        }

                        return true;
                    }

                    if (!hud.Input.IsPointInActiveModal(mouseScreen, windowWidth, windowHeight))
                    {
                        hudState.CreativeCatalog.ClearCarried();
                        hudState.ShowPlayerModal = false;
                        return true;
                    }

                    return true;
                }

                if (input.RightClickPressed)
                {
                    if (hud.InventoryTab.TryHitTestInventorySlot(mouseScreen, windowWidth, windowHeight, out ushort targetSlot))
                    {
                        _ = session.TryCreativeSpawnItem(
                            hudState.CreativeCatalog.CarriedItemId,
                            1,
                            targetSlot,
                            Carbon.Contracts.Items.CreativeInventoryOp.SetSlot);
                        return true;
                    }

                    hudState.CreativeCatalog.ClearCarried();
                    return true;
                }
            }

            return false;
        }

        if (input.LeftClickPressed &&
            hud.InventoryTab.TryHitTestCreativeSearchBox(mouseScreen, windowWidth, windowHeight, out bool clearClicked))
        {
            hudState.CreativeCatalog.SearchInput.IsFocused = true;
            if (clearClicked)
            {
                hudState.CreativeCatalog.SearchInput.Clear();
                hudState.CreativeCatalog.ScrollRow = 0;
            }

            return true;
        }

        if (input.LeftClickPressed)
        {
            hudState.CreativeCatalog.SearchInput.IsFocused = false;
        }

        if ((input.LeftClickPressed || input.RightClickPressed) &&
            hud.InventoryTab.TryHitTestCreativeCatalogItem(session, mouseScreen, windowWidth, windowHeight, out ushort catItemId, out int maxStack))
        {
            if (input.LeftClickPressed)
            {
                if (inventoryInput.CarriedSlot >= 0)
                {
                    ushort slot = (ushort)inventoryInput.CarriedSlot;
                    inventoryInput.ResetDragState();
                    inventoryInput.RequestDestroy(slot);
                }
                else if (input.ShiftHeld)
                {
                    _ = session.TryCreativeSpawnItem(catItemId, (ushort)Math.Clamp(maxStack, 1, ushort.MaxValue), 0, Carbon.Contracts.Items.CreativeInventoryOp.AddToBag);
                    hudState.CreativeCatalog.ClearCarried();
                }
                else if (hudState.CreativeCatalog.CarriedItemId != 0)
                {
                    if (hudState.CreativeCatalog.CarriedItemId == catItemId)
                    {
                        hudState.CreativeCatalog.CarriedQuantity = (ushort)Math.Min(Math.Max(1, maxStack), hudState.CreativeCatalog.CarriedQuantity + 1);
                    }
                    else
                    {
                        hudState.CreativeCatalog.ClearCarried();
                    }
                }
                else
                {
                    inventoryInput.ResetDragState();
                    hudState.CreativeCatalog.CarriedItemId = catItemId;
                    hudState.CreativeCatalog.CarriedQuantity = 1;
                }
            }
            else
            {
                if (hudState.CreativeCatalog.CarriedItemId != 0)
                {
                    hudState.CreativeCatalog.ClearCarried();
                }
                else
                {
                    _ = session.TryCreativeSpawnItem(catItemId, 1, 0, Carbon.Contracts.Items.CreativeInventoryOp.AddToBag);
                }
            }

            return true;
        }

        if (hudState.CreativeCatalog.CarriedItemId != 0)
        {
            if (input.LeftClickPressed)
            {
                if (hud.InventoryTab.TryHitTestInventorySlot(mouseScreen, windowWidth, windowHeight, out ushort targetSlot))
                {
                    _ = session.TryCreativeSpawnItem(
                        hudState.CreativeCatalog.CarriedItemId,
                        hudState.CreativeCatalog.CarriedQuantity,
                        targetSlot,
                        Carbon.Contracts.Items.CreativeInventoryOp.SetSlot);
                    if (!input.ShiftHeld)
                    {
                        hudState.CreativeCatalog.ClearCarried();
                    }

                    return true;
                }

                if (!hud.Input.IsPointInActiveModal(mouseScreen, windowWidth, windowHeight))
                {
                    hudState.CreativeCatalog.ClearCarried();
                    hudState.ShowPlayerModal = false;
                    return true;
                }

                return true;
            }

            if (input.RightClickPressed)
            {
                if (hud.InventoryTab.TryHitTestInventorySlot(mouseScreen, windowWidth, windowHeight, out ushort targetSlot))
                {
                    _ = session.TryCreativeSpawnItem(
                        hudState.CreativeCatalog.CarriedItemId,
                        1,
                        targetSlot,
                        Carbon.Contracts.Items.CreativeInventoryOp.SetSlot);
                    return true;
                }

                hudState.CreativeCatalog.ClearCarried();
                return true;
            }
        }

        return false;
    }
}
