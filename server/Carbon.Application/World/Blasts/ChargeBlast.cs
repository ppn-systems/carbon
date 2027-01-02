// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Blasts;

/// <summary>
/// A charge going off, in order: monsters, the thrower, then rock and what comes out of it. For a thrower who has left the rock
/// breaks and nobody is hurt or credited (ADR-228 D9); a thrower who is dead when it goes off counts as gone, and one it kills
/// itself keeps the credit for the whole blast. Call under the world lock.
/// </summary>
internal sealed class ChargeBlast(PlayerRegistry players, BlastMonsters monsters, BlastThrower self, BlastRocks rocks, float tileSize)
{
    public void GoOffLocked(in LitCharge charge)
    {
        // Asked once: the dead swing at nothing and are credited with nothing.
        PlayerState? thrower = players.FindByCharacter(charge.Thrower) is { IsDead: false } living ? living : null;
        if (thrower is not null)
        {
            float radius = charge.Charge.ReachTiles * tileSize;
            monsters.Strike(thrower, charge.At, radius, charge.Charge);
            self.Harm(thrower, charge.At, radius, charge.Charge);
        }

        rocks.BreakLocked(thrower, charge.At, charge.Charge);
    }
}
