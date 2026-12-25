// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Hud;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// What each mouse button means in the world, in the order it is asked. Read a list top to bottom: the first handler that
/// takes the press is the only one that gets it.
/// </summary>
internal static class PressOrder
{
    /// <summary>The right button, when no action is bound to it.</summary>
    public static PressList Right(IWorldSession session, HudOverlayRenderer hud, DemolishPress demolish)
    {
        BuildPaletteState palette = hud.State.BuildPalette;
        return new PressList(
            new QuickMovePress(session, hud),          // the hotbar, over whatever is in hand
            new DropToolPress(palette),                // an armed tool is put away before anything is built or pulled down
            new HammerPress(session, palette),         // a hammer opens the palette
            demolish);
    }

    /// <summary>The middle button, and a ping bound to a mouse button.</summary>
    public static PressList Middle(IWorldSession session, HudOverlayRenderer hud) =>
        new(
            new RadarPingPress(session, hud),          // on the radar the ping is for the tile shown, not the one behind it
            new BoundPingPress(session),
            new CreativePickPress(session, hud));
}
