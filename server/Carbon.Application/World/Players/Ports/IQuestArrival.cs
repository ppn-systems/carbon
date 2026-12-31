// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What the quests give a player who has entered. Call under the world lock.</summary>
internal interface IQuestArrival
{
    /// <summary>Brings the player's quests into the world.</summary>
    void EnterLocked(PlayerState state);
}
