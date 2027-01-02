// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Settings;
using Carbon.App.Input;

namespace Carbon.App.Gameplay.Input;

/// <summary>
/// The world scene's window hotkeys (moved out of <c>WorldGameplayScene.Update</c>): the Escape cascade (dialog, status
/// details, settings, windows, locked target, then the settings menu) and the keys that toggle the HUD, minimap, rest,
/// target cycling, the player-window tabs, the forge, the repair window and the Social panel (ADR-060).
/// </summary>
internal sealed class GameplayHotkeyRouter
{
    private readonly IWorldCombatView _combat;
    private readonly IPetSession _pets;
    private readonly IHeroRequests _hero;
    private readonly HudOverlay _hud;
    private readonly HudState _state;

    /// <summary>Initializes a new instance of the <see cref="GameplayHotkeyRouter"/> class.</summary>
    /// <param name="combat">The locked target and rest.</param>
    /// <param name="pets">The pets their window shows.</param>
    /// <param name="hero">Sends what the keys ask of the hero.</param>
    /// <param name="hud">The HUD (inventory dialog, status details, toasts, settings).</param>
    /// <param name="state">HUD window state.</param>
    public GameplayHotkeyRouter(IWorldCombatView combat, IPetSession pets, IHeroRequests hero, HudOverlay hud, HudState state)
    {
        _combat = combat ?? throw new ArgumentNullException(nameof(combat));
        _pets = pets ?? throw new ArgumentNullException(nameof(pets));
        _hero = hero ?? throw new ArgumentNullException(nameof(hero));
        _hud = hud ?? throw new ArgumentNullException(nameof(hud));
        _state = state ?? throw new ArgumentNullException(nameof(state));
    }

    /// <summary>Handles Escape: closes the innermost open thing, or opens the settings menu when nothing is open.</summary>
    /// <param name="input">This frame's input.</param>
    public void RouteEscape(in DesktopInputFrame input)
    {
        if (input.EscapePressed)
        {
            InGameWindow? top = _state.Windows.Current;
            if (_state.Chat.InputLine.IsTyping)
            {
                // ADR-058: Esc cancels the chat line first.
                _state.Chat.InputLine.Cancel();
            }
            else if (_hud.Reveal.TakesPresses)
            {
                _hud.Reveal.Escape();
            }
            else if (_state.Chat.Menu.IsOpen)
            {
                _state.Chat.Menu.Close();
            }
            else if (top?.TryEscapeBeforeDetails() == true)
            {
                // A field or a question of the window on top.
            }
            else if (_hud.Elements.StatusStrip.CloseStatusEffectDetails())
            {
                // ADR-029: Esc closes the status effect details first.
            }
            else if (top?.HandleEscape() == true)
            {
                // Something inside the window on top closed.
            }
            else if (top is not null)
            {
                _state.Windows.Close(top);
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
            else if (_combat.LockedTargetNetworkId != 0UL)
            {
                _hero.SetLockedTarget(0UL);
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
                _hud.Input.OpenWorldMapModal();
            }
        }

        if (input.ToggleRestPressed && !_state.Windows.HasOpen)
        {
            _ = _combat.Growth.TryToggleRest();
        }

        if (input.CycleTargetPressed && !_state.Windows.HasOpen)
        {
            _ = _hero.CycleNearestHostileTarget();
        }

        if (input.ToggleInventoryPressed)
        {
            _ = _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Inventory);
        }

        if (input.ToggleCraftPressed)
        {
            _ = _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Crafting);
        }

        if (input.ToggleForgePressed)
        {
            _hud.ForgeWindow.Toggle();
        }

        if (input.ToggleRepairPressed)
        {
            _hud.RepairWindow.Toggle();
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
                if (!_state.BuildPalette.IsOpen)
                {
                    _state.BuildPalette.Toggle();
                }
            }
        }

        if (!_state.IsAlone && input.ToggleSocialPressed)
        {
            if (_hud.SocialWindow.IsOpen)
            {
                _state.Windows.Close(_hud.SocialWindow);
            }
            else
            {
                _state.Windows.CloseAll();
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
                _hud.Input.OpenPetModal(_pets);
            }
        }
    }
}
