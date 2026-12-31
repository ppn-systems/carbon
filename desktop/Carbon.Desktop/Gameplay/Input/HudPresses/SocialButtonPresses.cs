// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Targeting;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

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
