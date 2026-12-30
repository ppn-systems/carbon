// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Grounds;
using Carbon.Contracts.Adventures.Defence;

namespace Carbon.Application.World.Defence;

/// <summary>
/// Closes a raid, however it went (ADR-096): the monsters leave, what broke stands again, the plot rests, everyone
/// concerned is told, and a win is paid. Call under the world lock.
/// </summary>
internal sealed class RaidEnd(
    RaidMonsters monsters, DefenceGrounds grounds, RaidRuins ruins, RaidMarks marks, RaidStatus status, RaidReward reward)
{
    /// <summary>Ends the battle with an outcome.</summary>
    public void Close(DefenceBattle battle, DefencePhase outcome)
    {
        monsters.Dismiss(battle);
        _ = grounds.Battles.Remove(battle);
        foreach ((int x, int y) in battle.Broken)
        {
            _ = ruins.Rebuild(x, y);
        }

        marks.Rest(battle);
        status.Push(battle, outcome);
        if (outcome == DefencePhase.Won)
        {
            reward.Pay(battle);
        }
    }
}
