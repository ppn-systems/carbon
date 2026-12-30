// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players.Steps;
using Carbon.Application.World.War.Arena;
using Carbon.Combat.War;
using Carbon.Maps.War;

namespace Carbon.Application.World.War.Matches;

/// <summary>Who stands on the flags of a war. Only used under the war world's lock. Allocation-free.</summary>
/// <param name="bodies">Where the fighters stand.</param>
/// <param name="protection">A fighter who steps up to take a flag gives up their protection (ADR-124 D3).</param>
/// <param name="telling">Tells of a flag that changed hands.</param>
/// <param name="tileSize">Tile size of the battlefield.</param>
internal sealed class GuildWarFlags(WarBodies bodies, PlayerProtection protection, GuildWarTelling telling, float tileSize)
{
    /// <summary>Advances every flag of a war one tick.</summary>
    public void Step(GuildWarMatch match, ushort tickRate)
    {
        GuildWar war = match.War;
        float reach = GuildWarRules.FlagRadiusTiles * tileSize;
        for (int flag = 0; flag < GuildWarScoreboard.FlagCount; flag++)
        {
            Vector2 centre = WarfieldLayout.GetFlagCentre(war.Arena, flag, tileSize);
            int owner = war.Board.Owner(flag);
            if (war.Board.StepFlag(flag, this.Standing(match.Sides[0], centre, reach, owner != 0), this.Standing(match.Sides[1], centre, reach, owner != 1), tickRate))
            {
                telling.Send(match);
            }
        }
    }

    private int Standing(GuildWarSide side, Vector2 centre, float reach, bool taking)
    {
        int count = 0;
        for (int i = 0; i < side.Count; i++)
        {
            WarFighter fighter = side.Fighters[i]!;
            if (fighter.IsFighting && bodies.IsWithin(fighter.State, centre, reach))
            {
                count++;
                if (taking)
                {
                    protection.EndLocked(fighter.State);
                }
            }
        }

        return count;
    }
}
