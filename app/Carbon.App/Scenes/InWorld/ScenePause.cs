// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Singleplayer.Lan;
using Carbon.App.Hud.Composition;
using Carbon.App.Gameplay.Pause;
using Carbon.App.Menu;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.App.Scenes.InWorld;

/// <summary>
/// The pause of the world on screen (ADR-199): reads the menu and the window each frame, tells the local server, and holds
/// the client's side with it.
/// </summary>
internal sealed class ScenePause(
    MenuStage stage,
    LocalWorlds worlds,
    DesktopOptions options,
    PlayTarget target,
    Action<bool> holdWorld,
    HudOverlayRenderer hud,
    SceneSound? sound)
{
    private readonly PauseWish _wish = new(paused => worlds.Host?.TrySetPaused(paused) == true);
    private bool _held;

    /// <summary>Takes this frame's situation; whether the world stands.</summary>
    public bool Step(IGameWindow window)
    {
        // A run that drives itself has no one to pause for (D8).
        bool played = stage.Capture is null && !options.Automation.DrivesItself;
        // The HUD shows what takes a second player from the moment one may come (ADR-203 D5). Only an own world has a door.
        if (target.IsOwnWorld)
        {
            hud.State.Lan = worlds.Host?.Lan ?? LanStatus.Closed;
        }

        this.Hold(_wish.Step(new PauseSituation(
            OwnWorld: target.IsOwnWorld && played,
            MenuOpen: hud.SettingsWindow.IsOpen && hud.State.IsVisible,
            Away: !window.IsFocused || window.IsMinimized,
            PauseWhenAway: hud.Settings.General.PauseWhenAway,
            OthersMayCome: hud.State.IsOpenToOthers)));
        return _held;
    }

    /// <summary>Lets the world go on: the scene is left, or the session has no world to show.</summary>
    public void Release()
    {
        _wish.Release();
        this.Hold(held: false);
    }

    private void Hold(bool held)
    {
        if (held == _held)
        {
            return;
        }

        _held = held;
        hud.State.IsWorldHeld = held;
        if (!held)
        {
            hud.State.AskedGameMode = null;
        }

        holdWorld(held);
        sound?.Hold(held);
    }
}
