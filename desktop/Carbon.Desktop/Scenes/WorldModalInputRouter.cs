// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Configuration.Modding;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Crafting;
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
    private float _backspaceHoldTime;
    private float _backspaceRepeatTime;

    public void HandleWorldMapModalInput(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt)
    {
        if (hudState.IsWorldMapInputCapturingText)
        {
            if (input.ConfirmPressed)
            {
                hud.WorldMapWindow.ConfirmWorldMapPinName();
            }

            if (input.BackspacePressed)
            {
                _backspaceHoldTime = 0f;
                _backspaceRepeatTime = 0f;
            }
            else if (input.BackspaceDown)
            {
                _backspaceHoldTime += dt;
                if (_backspaceHoldTime >= 0.36f)
                {
                    _backspaceRepeatTime += dt;
                    if (_backspaceRepeatTime >= 0.055f)
                    {
                        _backspaceRepeatTime = 0f;
                        _ = hud.WorldMapWindow.BackspaceWorldMapPinName();
                    }
                }
            }
            else
            {
                _backspaceHoldTime = 0f;
                _backspaceRepeatTime = 0f;
            }
        }
        else
        {
            _backspaceHoldTime = 0f;
            _backspaceRepeatTime = 0f;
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

    public void HandleSocialModalInput(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt)
    {
        if (hudState.IsSocialInputCapturingText)
        {
            if (input.ChatTabPressed)
            {
                _ = hud.SocialWindow.CycleSocialInputs();
            }

            if (input.ConfirmPressed)
            {
                _ = hud.SocialWindow.HandleSocialEnter(session.Social, session.LocalPlayerGold);
            }

            if (input.BackspacePressed)
            {
                _backspaceHoldTime = 0f;
                _backspaceRepeatTime = 0f;
            }
            else if (input.BackspaceDown)
            {
                _backspaceHoldTime += dt;
                if (_backspaceHoldTime >= 0.36f)
                {
                    _backspaceRepeatTime += dt;
                    if (_backspaceRepeatTime >= 0.055f)
                    {
                        _backspaceRepeatTime = 0f;
                        _ = hud.SocialWindow.BackspaceSocialInput();
                    }
                }
            }
            else
            {
                _backspaceHoldTime = 0f;
                _backspaceRepeatTime = 0f;
            }
        }
        else
        {
            _backspaceHoldTime = 0f;
            _backspaceRepeatTime = 0f;
            if (input.ConfirmPressed)
            {
                _ = hud.SocialWindow.HandleSocialEnter(session.Social, session.LocalPlayerGold);
            }
        }

        if (input.LeftClickPressed)
        {
            _ = hud.SocialWindow.HandleSocialClick(session.Social, input.MouseScreenPosition, windowWidth, windowHeight, session.Chat, session.LocalPlayerGold);
        }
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

        SettingsModalAction act = hud.SettingsWindow.HandleSettingsClick(mouseScreen, windowWidth, windowHeight);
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
        else if (hudState.ShowPlayerModal && hudState.ActivePlayerTab == PlayerModalTab.Crafting)
        {
            hud.CraftingTab.ScrollCrafting(scrollSlotDelta);
        }
        else if (hudState.ShowPlayerModal && hudState.ActivePlayerTab == PlayerModalTab.Character)
        {
            hud.CharacterTab.ScrollCharacterAttributes(scrollSlotDelta);
        }
        else if (hudState.ShowPlayerModal && hudState.ActivePlayerTab == PlayerModalTab.Inventory &&
                 hud.InventoryTab.ScrollCreativeCatalog(scrollSlotDelta, mouseScreenPosition, windowWidth, windowHeight))
        {
            // Creative catalog pane consumed wheel scroll.
        }
        else if (hudState.ShowForgeModal)
        {
            hud.ForgeWindow.ScrollForge(scrollSlotDelta);
        }
        else if (hudState.Trader is { } trader)
        {
            hud.TradeWindow.ScrollTradeStock(scrollSlotDelta, trader.ItemIds.Length);
        }
        else if (hudState.ShowWorldMapModal)
        {
            _ = hud.WorldMapWindow.HandleWorldMapScroll(-scrollSlotDelta, mouseScreenPosition, windowWidth, windowHeight);
        }
        else if (hudState.ShowCodexModal)
        {
            _ = hud.CodexWindow.HandleCodexScroll(session, scrollSlotDelta, mouseScreenPosition, windowWidth, windowHeight);
        }
        else if (hudState.ShowSocialModal)
        {
            _ = hud.SocialWindow.HandleSocialScroll(scrollSlotDelta, mouseScreenPosition, windowWidth, windowHeight);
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

    public void HandlePlayerModalInput(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt = 1f / 60f)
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
            if (hudState.IsCreativeSearchCapturingText)
            {
                if (input.BackspacePressed)
                {
                    _backspaceHoldTime = 0f;
                    _backspaceRepeatTime = 0f;
                }
                else if (input.BackspaceDown)
                {
                    _backspaceHoldTime += dt;
                    if (_backspaceHoldTime >= 0.36f)
                    {
                        _backspaceRepeatTime += dt;
                        if (_backspaceRepeatTime >= 0.055f)
                        {
                            _backspaceRepeatTime = 0f;
                            _ = hud.InventoryTab.BackspaceCreativeSearch();
                        }
                    }
                }
                else
                {
                    _backspaceHoldTime = 0f;
                    _backspaceRepeatTime = 0f;
                }
            }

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
        else if (hudState.ActivePlayerTab == PlayerModalTab.Character)
        {
            if (input.LeftClickPressed)
            {
                if (hud.CharacterTab.IsCharacterRespecPopupOpen &&
                    hud.CharacterTab.TryHitTestCharacterRespecPopup(mouseScreen, session, windowWidth, windowHeight, out bool confirmedRespec))
                {
                    if (confirmedRespec)
                    {
                        _ = session.TryRespecAttributes();
                    }
                }
                else if (hud.CharacterTab.IsCharacterUpgradePopupOpen &&
                    hud.CharacterTab.TryHitTestCharacterUpgradePopup(mouseScreen, session, windowWidth, windowHeight, out PrimaryAttributeId popupAttr, out ushort amount))
                {
                    if (amount > 0)
                    {
                        _ = session.TryAllocateCharacterPoint(PointAllocationKind.Attribute, (ushort)popupAttr, amount);
                    }
                }
                else if (!hud.Input.IsPointInActiveModal(mouseScreen, windowWidth, windowHeight))
                {
                    hud.CharacterTab.CloseCharacterRespecPopup();
                    hud.CharacterTab.CloseCharacterUpgradePopup();
                    CloseOrReturnFromPopupTab(hudState);
                }
                else if (hud.CharacterTab.TryHitTestCharacterBackToInventoryButton(mouseScreen, windowWidth, windowHeight))
                {
                    hud.CharacterTab.CloseCharacterRespecPopup();
                    hud.CharacterTab.CloseCharacterUpgradePopup();
                    hudState.ReturnToInventoryOnClose = false;
                    hudState.ActivePlayerTab = PlayerModalTab.Inventory;
                }
                else if (hud.CharacterTab.TryHitTestCharacterRespecButton(mouseScreen, windowWidth, windowHeight))
                {
                    if (RespecConfirmPopupWidget.HasAllocatedSteps(session))
                    {
                        hud.CharacterTab.OpenCharacterRespecPopup();
                    }
                }
                else if (hud.CharacterTab.TryHandleCharacterScrollbarClick(mouseScreen, windowWidth, windowHeight))
                {
                    // Jumped attribute scroll offset along the track.
                }
                else if (hud.CharacterTab.TryHitTestCharacterStatPlus(mouseScreen, windowWidth, windowHeight, out PrimaryAttributeId statTarget) &&
                         session.Progression.Current is { } progCfg)
                {
                    Carbon.Progression.Config.AttributeCostConfig costCurve = progCfg.GetAttributeCost(statTarget);
                    uint steps = session.GetAttributePoints(statTarget);
                    Span<ushort> choices = stackalloc ushort[3];
                    int choiceCount = AttributeUpgradePopupWidget.ResolveChoices(progCfg, statTarget, steps, session.LocalPlayerPower, choices);
                    if (choiceCount > 0)
                    {
                        ulong cost1 = costCurve.ComputeStepCost(steps);
                        if (choiceCount >= 2 && session.LocalPlayerPotential >= costCurve.ComputeBatchCost(steps, choices[1]))
                        {
                            hud.CharacterTab.OpenCharacterUpgradePopup(statTarget);
                        }
                        else if (session.LocalPlayerPotential >= cost1)
                        {
                            _ = session.TryAllocateCharacterPoint(PointAllocationKind.Attribute, (ushort)statTarget, 1);
                        }
                    }
                }
            }
        }
        else if (hudState.ActivePlayerTab == PlayerModalTab.Skills)
        {
            if (input.LeftClickPressed)
            {
                if (!hud.Input.IsPointInActiveModal(mouseScreen, windowWidth, windowHeight))
                {
                    CloseOrReturnFromPopupTab(hudState);
                }
                else if (hud.SkillsTab.TryHitTestSkillsBackToInventoryButton(mouseScreen, windowWidth, windowHeight))
                {
                    hudState.ReturnToInventoryOnClose = false;
                    hudState.ActivePlayerTab = PlayerModalTab.Inventory;
                }
                else if (hud.SkillsTab.TrySwitchSkillsModalTab(mouseScreen, windowWidth, windowHeight))
                {
                    // Switched between Active and Passive tabs.
                }
                else if (hud.SkillsTab.TryHandleSkillBarAssignment(session, mouseScreen, windowWidth, windowHeight, isRightClick: false, out byte slotIndex, out ushort assignId))
                {
                    _ = session.TryEquipSkillSlot(slotIndex, assignId);
                }
            }
            else if (input.RightClickPressed &&
                     hud.Input.IsPointInActiveModal(mouseScreen, windowWidth, windowHeight) &&
                     hud.SkillsTab.TryHandleSkillBarAssignment(session, mouseScreen, windowWidth, windowHeight, isRightClick: true, out byte clearSlot, out ushort clearId))
            {
                _ = session.TryEquipSkillSlot(clearSlot, clearId);
            }
        }
        else if (hudState.ActivePlayerTab == PlayerModalTab.Crafting)
        {
            this.HandleCraftingSearchKeys(in input, dt);
            if (input.LeftClickPressed)
            {
                if (!hud.Input.IsPointInActiveModal(mouseScreen, windowWidth, windowHeight))
                {
                    hudState.ShowPlayerModal = false;
                }
                else if (hud.CraftingTab.TryHandleCraftingClick(mouseScreen, session, windowWidth, windowHeight, out ushort recId, out ushort recQty) &&
                         recId != 0 && recQty != 0)
                {
                    _ = session.TryCraftRecipe(recId, recQty);
                }
            }
        }

        hudState.CarriedInventorySlot = inventoryInput.CarriedSlot;
    }

    private void HandleCraftingSearchKeys(in DesktopInputFrame input, float dt)
    {
        hudState.CraftingSearch.Step(dt);
        if (!hudState.IsCraftingSearchCapturingText)
        {
            return;
        }

        if (input.ConfirmPressed)
        {
            hudState.CraftingSearch.IsFocused = false;
        }
        else if (input.BackspacePressed)
        {
            _backspaceHoldTime = 0f;
            _backspaceRepeatTime = 0f;
        }
        else if (input.BackspaceDown)
        {
            _backspaceHoldTime += dt;
            if (_backspaceHoldTime >= 0.36f)
            {
                _backspaceRepeatTime += dt;
                if (_backspaceRepeatTime >= 0.055f)
                {
                    _backspaceRepeatTime = 0f;
                    _ = hudState.CraftingSearch.Backspace();
                }
            }
        }
        else
        {
            _backspaceHoldTime = 0f;
            _backspaceRepeatTime = 0f;
        }
    }

    public void HandleForgeModalInput(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (!input.LeftClickPressed)
        {
            return;
        }

        Vector2 mouseScreen = input.MouseScreenPosition;
        if (hud.Input.TryHitTestModalCloseButton(mouseScreen, windowWidth, windowHeight) ||
            !hud.Input.IsPointInActiveModal(mouseScreen, windowWidth, windowHeight))
        {
            hudState.ShowForgeModal = false;
        }
        else if (hud.ForgeWindow.TryHandleForgeEnchantClick(mouseScreen, session, windowWidth, windowHeight, out EnchantRequest enchant))
        {
            // The rune circle spins while the server rolls the line (ADR-052); the result effect plays when it arrives.
            if (enchant.IsValid && session.TryEnchantItem(enchant.SlotIndex, enchant.Action, enchant.ScrollItemId, enchant.LineIndex))
            {
                hud.BeginEnchantPending();
            }
        }
        else if (hud.ForgeWindow.TryHandleForgeSocketClick(mouseScreen, session, windowWidth, windowHeight, out SocketRequest socket))
        {
            if (socket.IsValid)
            {
                _ = session.TrySocketItem(socket.Action, socket.SlotIndex, socket.SocketIndex, socket.GemSlotIndex);
            }
        }
        else if (hud.ForgeWindow.TryHitTestForgeAnvilButton(mouseScreen, windowWidth, windowHeight))
        {
            int targetGear = hud.ResolveForgeTargetSlot(session);
            if (targetGear >= 0 && !hud.ForgeVfx.IsActive && hud.TryResolveForgeProtection(session, out ushort scroll) &&
                session.TryUpgradeInventoryItem((ushort)targetGear, scroll))
            {
                // The hammer charges while the server rolls; the outcome effect plays when its result arrives.
                hud.ForgeVfx.BeginCharge();
            }
        }
        else
        {
            _ = hud.ForgeWindow.TrySelectForgeGear(mouseScreen, session, windowWidth, windowHeight);
        }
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

    private static void CloseOrReturnFromPopupTab(HudUiState hudState)
    {
        if (hudState.ReturnToInventoryOnClose)
        {
            hudState.ReturnToInventoryOnClose = false;
            hudState.ActivePlayerTab = PlayerModalTab.Inventory;
        }
        else
        {
            hudState.ShowPlayerModal = false;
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
