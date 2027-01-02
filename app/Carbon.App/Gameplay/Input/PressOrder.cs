// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Hud.Composition;
using Carbon.App.Gameplay.Input.HudPresses;
using Carbon.App.Gameplay.Input.WorldPresses;
using Carbon.App.Gameplay.Interaction;
using Carbon.App.Gameplay.Trade;

namespace Carbon.App.Gameplay.Input;

/// <summary>
/// What each mouse button means in the world, in the order it is asked. Read a list top to bottom: the first handler that
/// takes the press is the only one that gets it.
/// </summary>
internal static class PressOrder
{
    /// <summary>The left button: a contest on the line first, then the HUD, then what is in hand, then what is under the cursor, then the strike.</summary>
    public static PressList Left(IWorldSession session, HudOverlay hud, PointerOverHud pointer, TraderSearch traders, IWindowOpener windows, SkillCasting skills, Striking striking)
    {
        BuildPaletteState palette = hud.State.BuildPalette;
        return new PressList(
            new FishFightPress(session.Fishing),               // ADR-208 D9: a press in a contest is only the zone's
            new NavigationBannerPress(hud),
            new MinimapPress(hud),
            new BuildPalettePress(session, hud),       // the palette is drawn over the hotbar's corner
            new StatusStripPress(session, hud),        // open details take a click anywhere, to close
            new HotbarPress(session.Bag, hud),
            new SkillBarPress(session, hud, skills),
            new HudTakesPress(pointer),                // the rest of a widget: between its buttons nothing is struck
            new PartyPingPress(session.Parties),               // a held ping key turns the click into a ping, whatever is in hand
            new BlueprintPress(session.Building, session, palette),      // a tool in hand works on the ground, not on who stands there
            new OrderToolPress(session.Building, session, palette),
            new TalkGoalTraderPress(session, session.Quests, traders, windows), // the talk a quest asks for wins over the trade
            new TraderPress(traders),                    // a trading smith is asked for its trade before its forge
            new EntityPress(session, session, session, session.Quests, session, hud, windows),    // locks a monster and lets the press go on
            new HammerPress(session, palette),
            new KitPress(session.Building, session, session, session, palette),
            striking);
    }

    /// <summary>The left button while the hero is down: only what looks at the HUD, and the ping that calls the party.</summary>
    public static PressList LeftWhileDown(IWorldSession session, HudOverlay hud, PointerOverHud pointer) =>
        new(
            new NavigationBannerPress(hud),
            new MinimapPress(hud),
            new StatusStripPress(session, hud),
            new HudTakesPress(pointer),
            new PartyPingPress(session.Parties));

    /// <summary>The middle button while the hero is down: the pings alone.</summary>
    public static PressList MiddleWhileDown(IWorldSession session, HudOverlay hud) =>
        new(new RadarPingPress(session.Parties, hud), new BoundPingPress(session.Parties));

    /// <summary>The right button.</summary>
    public static PressList Right(IWorldSession session, HudOverlay hud, PointerOverHud pointer, DemolishPress demolish)
    {
        BuildPaletteState palette = hud.State.BuildPalette;
        return new PressList(
            new QuickMovePress(session.Bag, hud),          // the hotbar, over whatever is in hand
            new DropToolPress(palette),                // an armed tool is put away before anything is built or pulled down
            new HudTakesPress(pointer),                // nothing behind a widget is opened or pulled down
            new HammerPress(session, palette),
            demolish);
    }

    /// <summary>The middle button, and a ping bound to a mouse button.</summary>
    public static PressList Middle(IWorldSession session, HudOverlay hud, PointerOverHud pointer) =>
        new(
            new RadarPingPress(session.Parties, hud),          // on the radar the ping is for the tile shown, not the one behind it
            new BoundPingPress(session.Parties),               // the ping needs no click, so the HUD does not take it
            new CreativePickPress(session.Bag, session, session, session, hud, pointer));
}
