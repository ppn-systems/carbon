// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Blasts;

/// <summary>
/// A charge going off, in order: monsters, the thrower, then rock and what comes out of it. A thrower who has left hurts
/// and is credited with nothing (ADR-228 D9). Call under the world lock.
/// </summary>
internal sealed class ChargeBlast(PlayerRegistry players, BlastMonsters monsters, BlastThrower self, float tileSize)
{
    public void GoOffLocked(in LitCharge charge)
    {
        PlayerState? thrower = players.FindByCharacter(charge.Thrower);
        if (thrower is null)
        {
            return;
        }

        float radius = charge.Charge.ReachTiles * tileSize;
        monsters.Strike(thrower, charge.At, radius, charge.Charge);
        self.Harm(thrower, charge.At, radius, charge.Charge);
    }
}
