// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Singleplayer.Lan;
using Carbon.Desktop.Gameplay.Pause;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Menu;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>
/// The pause of the world on screen (ADR-199): reads the menu and the window each frame, tells the local server, and holds
/// the client's side with it.
/// </summary>
internal sealed class ScenePause(MenuFlow flow, HudOverlayRenderer hud, SceneSound? sound)
{
    private readonly PauseWish _wish = new(flow.LocalWorld.TrySetPaused);
    private bool _held;

    /// <summary>Takes this frame's situation; whether the world stands.</summary>
    public bool Step(IGameWindow window)
    {
        // A run that drives itself has no one to pause for (D8).
        bool played = flow.Capture is null && !flow.Options.Automation.DrivesItself;
        // The HUD shows what takes a second player from the moment one may come (ADR-203 D5). Only an own world has a door.
        if (flow.Target.IsOwnWorld)
        {
            hud.State.Lan = flow.LocalWorld.Lan ?? LanStatus.Closed;
        }

        this.Hold(_wish.Step(new PauseSituation(
            OwnWorld: flow.Target.IsOwnWorld && played,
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

        flow.Session.HoldWorld(held);
        sound?.Hold(held);
    }
}
