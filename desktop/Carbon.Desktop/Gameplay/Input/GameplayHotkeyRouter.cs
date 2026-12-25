// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Input;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Settings;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// The world scene's window hotkeys (moved out of <c>WorldGameplayScene.Update</c>): the Escape cascade (dialog, status
/// details, settings, windows, locked target, then the settings menu) and the keys that toggle the HUD, minimap, rest,
/// target cycling, the player-window tabs, the forge, the repair window and the Social panel (ADR-060).
/// </summary>
internal sealed class GameplayHotkeyRouter
{
    private readonly IWorldSession _session;
    private readonly HudOverlayRenderer _hud;
    private readonly HudUiState _state;
    private readonly InventoryInputController _inventoryInput;
    private readonly RepairInteraction _repair;
    private readonly Action _toggleForge;

    /// <summary>Initializes a new instance of the <see cref="GameplayHotkeyRouter"/> class.</summary>
    /// <param name="session">World session.</param>
    /// <param name="hud">HUD renderer (inventory dialog, status details, toasts, settings).</param>
    /// <param name="state">HUD window state.</param>
    /// <param name="inventoryInput">Inventory input, whose drag a window change resets.</param>
    /// <param name="repair">Repair window interaction.</param>
    /// <param name="toggleForge">Opens or closes the forge window.</param>
    public GameplayHotkeyRouter(IWorldSession session, HudOverlayRenderer hud, HudUiState state, InventoryInputController inventoryInput, RepairInteraction repair, Action toggleForge)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _hud = hud ?? throw new ArgumentNullException(nameof(hud));
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _inventoryInput = inventoryInput ?? throw new ArgumentNullException(nameof(inventoryInput));
        _repair = repair ?? throw new ArgumentNullException(nameof(repair));
        _toggleForge = toggleForge ?? throw new ArgumentNullException(nameof(toggleForge));
    }

    /// <summary>Handles Escape: closes the innermost open thing, or opens the settings menu when nothing is open.</summary>
    /// <param name="input">This frame's input.</param>
    public void RouteEscape(in DesktopInputFrame input)
    {
        if (input.EscapePressed)
        {
            HudWindow? top = _state.Windows.Current;
            if (_state.Chat.InputLine.IsTyping)
            {
                // ADR-058: Esc cancels the chat line first.
                _state.Chat.InputLine.Cancel();
            }
            else if (_state.Chat.Menu.IsOpen)
            {
                _state.Chat.Menu.Close();
            }
            else if (top == _hud.SocialWindow)
            {
                // ADR-066: Esc closes active confirm dialog / blurs focused input before closing the Social modal.
                if (!_hud.SocialWindow.HandleSocialEscape())
                {
                    _state.Windows.Close(_hud.SocialWindow);
                }
            }
            else if (top == _hud.PlayerWindow && _hud.InventoryDialog.IsOpen)
            {
                _hud.InventoryDialog.Close();
            }
            else if (top == _hud.PlayerWindow && _hud.CraftingTab.IsCapturingText)
            {
                _hud.CraftingTab.Search.IsFocused = false;
            }
            else if (top == _hud.PlayerWindow && _hud.InventoryTab.IsCapturingText)
            {
                _hud.InventoryTab.Creative.SearchInput.IsFocused = false;
            }
            else if (_hud.StatusStrip.CloseStatusEffectDetails())
            {
                // ADR-029: Esc closes the status effect details first.
            }
            else if (top == _hud.SettingsWindow)
            {
                if (!_hud.SettingsWindow.HandleSettingsEscape())
                {
                    _state.Windows.Close(_hud.SettingsWindow);
                }
            }
            else if (top == _hud.WorldMapWindow && _hud.WorldMapWindow.IsCapturingText)
            {
                _hud.WorldMapWindow.ConfirmWorldMapPinName();
            }
            else if (top == _hud.PlayerWindow &&
                     _hud.PlayerWindow.ActiveTab == PlayerModalTab.Character &&
                     (_hud.CharacterTab.IsCharacterRespecPopupOpen || _hud.CharacterTab.IsCharacterUpgradePopupOpen))
            {
                _hud.CharacterTab.CloseCharacterRespecPopup();
                _hud.CharacterTab.CloseCharacterUpgradePopup();
            }
            else if (top == _hud.PlayerWindow &&
                     (_hud.PlayerWindow.ActiveTab is PlayerModalTab.Character or PlayerModalTab.Skills) &&
                     _hud.PlayerWindow.ReturnToInventoryOnClose)
            {
                _hud.PlayerWindow.ReturnToInventoryOnClose = false;
                _hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
            }
            else if (top == _hud.LuckyWheelWindow && _hud.LuckyWheelWindow.HandleLuckyWheelEscape(_session))
            {
                // ADR-082: Esc skips the active wheel spin animation (or dismisses the reward showcase) first.
            }
            else if (top == _hud.SkillMasterWindow && _hud.SkillMasterWindow.HandleSkillMasterEscape())
            {
                // The question on top closes before its window.
            }
            else if (top is not null)
            {
                _state.Windows.Close(top);
                _inventoryInput.ResetDragState();
            }
            else if (_state.BuildPalette.IsDragging)
            {
                _state.BuildPalette.CancelDrag();
            }
            else if (_state.BuildPalette.HasActiveTool)
            {
                _state.BuildPalette.ClearTool();
            }
            else if (_state.BuildPalette.IsOpen)
            {
                _state.BuildPalette.Close();
            }
            else if (_session.LockedTargetNetworkId != 0UL)
            {
                _session.SetLockedTarget(0UL);
            }
            else if (_state.PlayerTargets.Count > 0)
            {
                _state.PlayerTargets.Clear();
            }
            else
            {
                _hud.OpenSettings(SettingsPage.Menu);
            }
        }
    }

    /// <summary>Handles the window and HUD toggle keys: a window's key toggles it, another window's key switches to it.</summary>
    /// <param name="input">This frame's input.</param>
    public void RouteToggles(in DesktopInputFrame input)
    {
        if (_state.IsCapturingText)
        {
            return;
        }

        if (input.ToggleHudPressed)
        {
            _state.IsVisible = !_state.IsVisible;
        }

        if (input.ToggleMinimapPressed)
        {
            if (_hud.WorldMapWindow.IsOpen)
            {
                _state.Windows.Close(_hud.WorldMapWindow);
            }
            else
            {
                _inventoryInput.ResetDragState();
                _hud.Input.OpenWorldMapModal(_session);
            }
        }

        if (input.ToggleRestPressed && !_state.Windows.HasOpen)
        {
            _ = _session.TryToggleRest();
        }

        if (input.CycleTargetPressed && !_state.Windows.HasOpen)
        {
            _ = _session.CycleNearestHostileTarget();
        }

        if (input.ToggleInventoryPressed)
        {
            _inventoryInput.ResetDragState();
            _ = _hud.PlayerWindow.OpenOrToggle(_session, PlayerModalTab.Inventory);
        }

        if (input.ToggleCraftPressed)
        {
            _inventoryInput.ResetDragState();
            _ = _hud.PlayerWindow.OpenOrToggle(_session, PlayerModalTab.Crafting);
        }

        if (input.ToggleForgePressed)
        {
            _toggleForge();
        }

        if (input.ToggleRepairPressed)
        {
            _inventoryInput.ResetDragState();
            _repair.Toggle();
        }

        if (input.ToggleBuildPalettePressed)
        {
            if (!_state.Windows.HasOpen)
            {
                _state.BuildPalette.Toggle();
            }
            else
            {
                // The palette hides under a window, so its key brings it back rather than closing it unseen.
                _state.Windows.CloseAll();
                _inventoryInput.ResetDragState();
                if (!_state.BuildPalette.IsOpen)
                {
                    _state.BuildPalette.Toggle();
                }
            }
        }

        if (!_state.IsSingleplayer && input.ToggleSocialPressed)
        {
            if (_hud.SocialWindow.IsOpen)
            {
                _state.Windows.Close(_hud.SocialWindow);
            }
            else
            {
                _state.Windows.CloseAll();
                _inventoryInput.ResetDragState();
                _hud.SocialWindow.Open(_hud.SocialWindow.State.ActiveTab);
            }
        }

        if (input.ToggleQuestsPressed)
        {
            if (_hud.QuestWindow.IsOpen)
            {
                _state.Windows.Close(_hud.QuestWindow);
            }
            else
            {
                _hud.QuestWindow.Open(0UL);
            }
        }

        if (input.ToggleCodexPressed)
        {
            if (_hud.CodexWindow.IsOpen)
            {
                _state.Windows.Close(_hud.CodexWindow);
            }
            else
            {
                _inventoryInput.ResetDragState();
                _hud.Input.OpenCodexModal();
            }
        }

        if (input.TogglePetsPressed)
        {
            if (_hud.PetsWindow.IsOpen)
            {
                _state.Windows.Close(_hud.PetsWindow);
            }
            else
            {
                _inventoryInput.ResetDragState();
                _hud.Input.OpenPetModal(_session);
            }
        }
    }
}
