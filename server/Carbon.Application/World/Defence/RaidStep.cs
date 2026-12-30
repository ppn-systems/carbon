// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Grounds;
using Carbon.Contracts.Adventures.Defence;
using Carbon.Maps.Building.Defence;

namespace Carbon.Application.World.Defence;

/// <summary>
/// What one tick of the clock does to a raid (ADR-096): at a full second the clock judges it, then it ends, or the next
/// wave comes, and the monsters strike. Call under the world lock.
/// </summary>
internal sealed class RaidStep(
    RaidMonsters monsters, RaidDefenders defenders, RaidWaves waves, RaidSiege siege, RaidEnd end, RaidStatus status,
    GuardPosts posts)
{
    /// <summary>Carries out what the tick of the battle's clock gave.</summary>
    public void Take(DefenceBattle battle, RaidVerdict verdict)
    {
        if (verdict == RaidVerdict.SecondPassed)
        {
            monsters.Prune(battle);
            verdict = battle.Clock.Second(defenders.Holds(battle), battle.Monsters.Count);
        }

        switch (verdict)
        {
            case RaidVerdict.PostFallen:
                end.Close(battle, DefencePhase.PostFallen);
                return;
            case RaidVerdict.Abandoned:
                end.Close(battle, DefencePhase.Abandoned);
                return;
            case RaidVerdict.Won:
                end.Close(battle, DefencePhase.Won);
                return;
            case RaidVerdict.NextWave:
                waves.Spawn(battle);
                break;
            case RaidVerdict.Fighting:
                break;
            case RaidVerdict.Waiting:
            case RaidVerdict.SecondPassed:
            default:
                return;
        }

        siege.Strike(battle);
        if (posts.Stands(battle.PostX, battle.PostY))
        {
            status.Push(battle, DefencePhase.Active);
        }
    }
}
