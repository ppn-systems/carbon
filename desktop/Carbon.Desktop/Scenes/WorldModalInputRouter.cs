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
    private readonly CreativeCatalogInput _creative = new(session, hud, hudState, inventoryInput);

    /// <summary>Saves the pack choices once the pause menu no longer shows its mods page, whichever way it was left.</summary>
    public void SaveModChoicesOnLeave(bool leavingWorld = false)
    {
        if (hud.SettingsWindow.Widget.Mods.State.IsDirty && (leavingWorld || !(hud.SettingsWindow.IsOpen && hud.SettingsWindow.Widget.CurrentPage == SettingsPage.Mods)))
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
                ModToggleStore.Save(modsDir, hud.SettingsWindow.Widget.Mods.State.BuildToggleDocument());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"[Mods] Could not write the pack choices: {ex.Message}");
                hud.Toasts.Push(GameText.Get("settings.mods_save_failed"), NoticeTone.Warning);
                hud.SettingsWindow.Widget.Mods.State.Load(modsDir, session.ServerModAssets?.ServerMods ?? [], session.IsConnected);
                return;
            }
        }

        hud.SettingsWindow.Widget.Mods.State.MarkSaved();
        flow.Mods.ReloadLocalModAssets();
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
            hudState.Windows.Close(hud.SettingsWindow);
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
            hudState.Windows.Close(hud.SettingsWindow);
        }
        else if (act == SettingsModalAction.LeaveRun)
        {
            _ = session.Rift.View.IsRunning
                ? session.Rift.TrySend(RiftAction.Leave, 0UL, 0)
                : session.Tower.TrySend(TowerAction.Leave, 0UL, 0);
            hudState.Windows.Close(hud.SettingsWindow);
        }
        else if (act == SettingsModalAction.ReturnToTitle)
        {
            startPendingLogout(flow.ReturnToTitleAsync());
        }
        else if (act == SettingsModalAction.SignOut)
        {
            startPendingLogout(flow.SignIns.SignOutAsync(flow.ReturnToTitleAsync));
        }
        else if (act == SettingsModalAction.ZoomChanged && !options.MacroView)
        {
            applyZoomPreset(hud.Settings.Display.CameraZoomPreset);
        }
        else if (act == SettingsModalAction.LockedGameModeAttempt)
        {
            hud.Toasts.Push(GameText.Get("settings.gamemode_requires_cheats"), NoticeTone.Warning);
        }
        else if (act == SettingsModalAction.ToggleLocalGameMode && flow.Target.IsSingleplayer && hudState.LocalCheatsEnabled)
        {
            Carbon.Contracts.Common.GameMode nextMode = session.IsLocalPlayerCreative
                ? Carbon.Contracts.Common.GameMode.Survival
                : Carbon.Contracts.Common.GameMode.Creative;
            if (flow.LocalWorld.TrySetGameMode(nextMode))
            {
                hud.Toasts.Push(
                    GameText.Get(nextMode == Carbon.Contracts.Common.GameMode.Creative
                        ? "settings.gamemode_switched_creative"
                        : "settings.gamemode_switched_survival"),
                    NoticeTone.Info);
            }
        }
        else if (act == SettingsModalAction.ToggleLocalCheats && flow.Target.IsSingleplayer && flow.Target.ActiveLocalWorld is { } activeWorld)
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
                flow.Target.PlayLocally(updated);
                hudState.LocalCheatsEnabled = updated.AllowCheats;
                hudState.LocalCheatsUsed = updated.CheatsUsed;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The running world has the change already; only the file is behind.
                Console.Error.WriteLine($"[Worlds] Could not write the world: {ex.Message}");
                hud.Toasts.Push(GameText.Get("singleplayer.status.save_failed"), NoticeTone.Warning);
                hudState.LocalCheatsEnabled = nextCheats;
                hudState.LocalCheatsUsed |= nextCheats;
            }
            hud.Toasts.Push(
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

        if (hud.InventoryTab.Dialog.IsOpen)
        {
            hud.InventoryTab.Dialog.Adjust(-scrollSlotDelta);
        }
        else if (this.WindowTookWheel(scrollSlotDelta, mouseScreenPosition, windowWidth, windowHeight))
        {
            // The window on top used the wheel.
        }
        else if (hud.Elements.Chat.HandleChatScroll(scrollSlotDelta, mouseScreenPosition, windowWidth, windowHeight))
        {
            // The wheel over the chat panel scrolls its history (ADR-058).
        }
        else if (hud.Elements.Minimap.TryZoomMinimap(mouseScreenPosition, -scrollSlotDelta, windowWidth))
        {
            // The wheel over the minimap zooms it instead of cycling the hotbar.
        }
        else if (!hudState.Windows.HasOpen && !hudState.BuildPalette.IsOpen)
        {
            int nextSlot = (((session.SelectedHotbarSlot + scrollSlotDelta) % 9) + 9) % 9;
            session.Bag.SelectHotbarSlot((byte)nextSlot);
        }
    }

    public void HandlePlayerModalInput(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (hud.InventoryTab.Dialog.IsOpen && hud.PlayerWindow.ActiveTab == PlayerModalTab.Inventory)
        {
            inventoryInput.HandleTabInput(in input, windowWidth, windowHeight);
            hud.InventoryTab.CarriedSlot = inventoryInput.CarriedSlot;
            return;
        }

        Vector2 mouseScreen = input.MouseScreenPosition;
        if (hud.PlayerWindow.ActiveTab == PlayerModalTab.Inventory)
        {
            if (session.IsLocalPlayerCreative && _creative.TryHandle(in input, windowWidth, windowHeight))
            {
                return;
            }

            if (input.LeftClickPressed &&
                hud.InventoryTab.TryHitTestInventoryCharacterDetailsButton(mouseScreen, windowWidth, windowHeight))
            {
                inventoryInput.ResetDragState();
                hud.PlayerWindow.ReturnToInventoryOnClose = true;
                hud.PlayerWindow.ActiveTab = PlayerModalTab.Character;
            }
            else if (input.LeftClickPressed &&
                     hud.InventoryTab.TryHitTestInventorySkillsButton(mouseScreen, windowWidth, windowHeight))
            {
                if (hud.PlayerWindow.HasAccessibleClassSkills(session))
                {
                    inventoryInput.ResetDragState();
                    hud.PlayerWindow.ReturnToInventoryOnClose = true;
                    hud.PlayerWindow.ActiveTab = PlayerModalTab.Skills;
                }
                else
                {
                    hud.Toasts.Push(Abstractions.Localization.GameText.Get("notice.skills_need_class"), NoticeTone.Warning);
                }
            }
            else if (input.LeftClickPressed &&
                     hud.InventoryTab.TryHitTestInventorySortButton(mouseScreen, windowWidth, windowHeight))
            {
                inventoryInput.ResetDragState();
                _ = session.Bag.TrySortInventory();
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
            HudWindowInput frame = WindowFrames.Of(in input, windowWidth, windowHeight);
            hud.Input.DeliverInput(session, in frame);
        }

        hud.InventoryTab.CarriedSlot = inventoryInput.CarriedSlot;
    }

    private bool WindowTookWheel(int notches, Vector2 mouse, int windowWidth, int windowHeight)
    {
        HudWindowInput frame = new(mouse, windowWidth, windowHeight);
        return hud.Input.DeliverWheel(session, in frame, notches);
    }

    public void HandleCarriedDrop(in DesktopInputFrame input)
    {
        if (!input.DropItemPressed || hudState.IsCapturingText || !hud.PlayerWindow.IsOpen || inventoryInput.CarriedSlot < 0 || hud.InventoryTab.Dialog.IsOpen)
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
}
