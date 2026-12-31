// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Input;
using Carbon.Desktop.Ui.Fonts;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>The buttons drawn over the world. A hidden HUD has none, so its click is the world's.</summary>
internal sealed class HudButtonPresses(
    IWorldTerrainView terrain,
    IWorldCombatView combat,
    IWorldEconomyView economy,
    HudOverlayRenderer hud,
    TreasureInteraction treasure,
    SocialButtonPresses social)
{
    public bool Handle(in DesktopInputFrame input, int width, int height) =>
        hud.State.IsVisible &&
        ((input.LeftClickPressed && hud.Elements.RiftRun.HandleRiftRunClick(terrain, economy.Rift, input.MouseScreenPosition, width)) ||
        (input.LeftClickPressed && hud.Elements.NightSleep.HandleClick(combat.Pose, input.MouseScreenPosition, width, height)) ||
        (input.LeftClickPressed && hud.Elements.TowerRun.HandleTowerRunClick(terrain, economy.Tower, input.MouseScreenPosition, width)) ||
        (!hud.State.IsAlone && social.Handle(in input, width, height)) ||
        this.HandleTreasureClick(in input, width, height));

    // The server's countdown: the ring draws itself over it.
    // A click on the hunt's card must not also swing at the world behind it.
    private bool HandleTreasureClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed)
        {
            return false;
        }

        UiScaleState ui = hud.UiScale;
        ui.Resize(width, height);
        return treasure.HandleClick(
            ui.ToCanvas(input.MouseScreenPosition),
            ui.CanvasWidth,
            hud.Elements.Column.TreasureTrackerTop(ui.CanvasWidth),
            terrain.Treasure.View,
            hud.State.FrameTime,
            terrain.Treasure.TryDig,
            terrain.Treasure.TryGiveUp);
    }
}
