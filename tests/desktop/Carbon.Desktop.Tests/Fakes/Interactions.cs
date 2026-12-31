// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>The interact key and the windows it opens, over one session, wired as the world scene wires them.</summary>
internal static class Interactions
{
    public static InteractionController Controller(IWorldSession session) => new(
        session,
        session.Travel,
        session,
        session,
        session,
        session.Quests,
        new InteractionRequests(session, session.Building, session.Smelting, session.Storage, session.Trading, session.Mail, session.Social));

    public static WindowOpener Opener(IWorldSession session, HudOverlayRenderer hud) =>
        new(session, session, session.Auction, session.Bounties, hud);
}
