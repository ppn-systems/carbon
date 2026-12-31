// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Gameplay;

/// <summary>The presses and keys of the pause menu in the world, and what they ask of the game.</summary>
internal sealed class PauseMenu(
    IWorldEconomyView economy,
    HudOverlayRenderer hud,
    PlayEntrance entrance,
    LocalWorlds worlds,
    LocalWorldSettings world,
    Action<int> applyZoomPreset,
    Action<Task> startPendingLogout)
{
    public void Click(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (!input.LeftClickPressed)
        {
            return;
        }

        Vector2 mouse = input.MouseScreenPosition;
        if (!hud.Input.IsPointInActiveModal(mouse, windowWidth, windowHeight))
        {
            hud.State.Windows.Close(hud.SettingsWindow);
            return;
        }

        this.Apply(hud.SettingsWindow.HandleSettingsClick(mouse, windowWidth, windowHeight));
    }

    /// <summary>Gives the Mods page its keys.</summary>
    public void HandleModsPageKeys(IInputState input, int windowWidth, int windowHeight) =>
        this.Apply(hud.SettingsWindow.UpdateModsPage(input, windowWidth, windowHeight));

    private void Asked(bool sent)
    {
        if (!sent)
        {
            hud.Toasts.Push(GameText.Get("settings.lan_no_answer"), NoticeTone.Warning);
        }
    }

    private void Apply(SettingsModalAction act)
    {
        switch (act)
        {
            case SettingsModalAction.Resume:
                hud.State.Windows.Close(hud.SettingsWindow);
                break;
            case SettingsModalAction.LeaveRun:
                _ = economy.Rift.View.IsRunning
                    ? economy.Rift.TryLeave()
                    : economy.Tower.TryLeave();
                hud.State.Windows.Close(hud.SettingsWindow);
                break;
            case SettingsModalAction.ReturnToTitle:
                startPendingLogout(entrance.ReturnToTitleAsync());
                break;
            case SettingsModalAction.SignOut:
                startPendingLogout(entrance.SignIns.SignOutAsync(entrance.ReturnToTitleAsync));
                break;
            case SettingsModalAction.ZoomChanged:
                applyZoomPreset(hud.Settings.Display.CameraZoomPreset);
                break;
            case SettingsModalAction.LockedGameModeAttempt:
                hud.Toasts.Push(GameText.Get("settings.gamemode_requires_cheats"), NoticeTone.Warning);
                break;
            case SettingsModalAction.OneLifeCheatsAttempt:
                hud.Toasts.Push(GameText.Get("singleplayer.hint.one_life_cheats"), NoticeTone.Warning);
                break;
            case SettingsModalAction.ToggleLocalGameMode:
                world.ToggleGameMode();
                break;
            case SettingsModalAction.ToggleLocalCheats:
                world.ToggleCheats();
                break;
            case SettingsModalAction.OpenLan:
                this.Asked(worlds.Host.TrySetLanOpen(true));
                break;
            case SettingsModalAction.CloseLan:
                this.Asked(worlds.Host.TrySetLanOpen(false));
                break;
            case SettingsModalAction.SendOutGuest:
                this.Asked(worlds.Host.TrySendOut(hud.SettingsWindow.Widget.Lan.Chosen));
                break;
            case SettingsModalAction.None:
            case SettingsModalAction.SettingChanged:
            default:
                break;
        }
    }
}
