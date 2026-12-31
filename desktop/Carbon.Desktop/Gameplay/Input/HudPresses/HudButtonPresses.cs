// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Targeting;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Input;
using Carbon.Desktop.Ui.Fonts;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>The buttons drawn over the world. A hidden HUD has none, so its click is the world's.</summary>
internal sealed class HudButtonPresses(
    IWorldSession session,
    HudOverlayRenderer hud,
    TreasureInteraction treasure,
    PartyInteraction party,
    GuildWarInteraction guildWars,
    DuelInteraction duels,
    TradeRequests tradeRequests,
    PlayerTargetFrame targetFrame)
{
    public bool Handle(in DesktopInputFrame input, int width, int height) =>
        hud.State.IsVisible &&
        ((input.LeftClickPressed && hud.Elements.RiftRun.HandleRiftRunClick(session, session.Rift, input.MouseScreenPosition, width)) ||
        (input.LeftClickPressed && hud.Elements.NightSleep.HandleClick(session.Pose, input.MouseScreenPosition, width, height)) ||
        (input.LeftClickPressed && hud.Elements.TowerRun.HandleTowerRunClick(session, session.Tower, input.MouseScreenPosition, width)) ||
        (!hud.State.IsAlone &&
            (party.HandleHudClick(in input, width, height) ||
            guildWars.HandleHudClick(in input, width, height) ||
            duels.HandleHudClick(in input, width, height) ||
            tradeRequests.HandleCard(in input, width, height) ||
            targetFrame.HandleClick(in input, width, height))) ||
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
            session.Treasure.View,
            hud.State.FrameTime,
            session.Treasure.TryDig,
            session.Treasure.TryGiveUp);
    }
}
