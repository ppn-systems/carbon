// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Gameplay.Duels;
using Carbon.App.Gameplay.GuildWars;
using Carbon.App.Gameplay.Parties;
using Carbon.App.Gameplay.PlayerTrade;
using Carbon.App.Gameplay.Targeting;
using Carbon.App.Input;

namespace Carbon.App.Gameplay.Input.HudPresses;

/// <summary>The buttons over the world that take a second player: party, guild war, duel, trade and the player targeted.</summary>
internal sealed class SocialButtonPresses(
    PartyInteraction party,
    GuildWarInteraction guildWars,
    DuelInteraction duels,
    TradeRequests tradeRequests,
    PlayerTargetFrame targetFrame)
{
    /// <summary>Asks each in turn whether the click was its own; the first that takes it ends the asking.</summary>
    public bool Handle(in DesktopInputFrame input, int width, int height) =>
        party.HandleHudClick(in input, width, height) ||
        guildWars.HandleHudClick(in input, width, height) ||
        duels.HandleHudClick(in input, width, height) ||
        tradeRequests.HandleCard(in input, width, height) ||
        targetFrame.HandleClick(in input, width, height);
}
