// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Blasts;

/// <summary>
/// A charge going off, in order: monsters, the one who set it, then rock and what comes out of it. For an owner who has left
/// the rock breaks and nobody is hurt or credited (ADR-228 D9); one who is dead when it goes off counts as gone, and one it
/// kills keeps the credit for the whole blast. Call under the world lock.
/// </summary>
internal sealed class ChargeBlast(PlayerRegistry players, BlastMonsters monsters, BlastSelfHarm self, BlastRocks rocks, float tileSize)
{
    public void GoOffLocked(in LitCharge charge)
    {
        // Asked once: the dead swing at nothing and are credited with nothing.
        PlayerState? owner = players.FindByCharacter(charge.Owner) is { IsDead: false } living ? living : null;
        if (owner is not null)
        {
            float radius = charge.Charge.ReachTiles * tileSize;
            monsters.Strike(owner, charge.At, radius, charge.Charge);
            self.Harm(owner, charge.At, radius, charge.Charge);
        }

        rocks.BreakLocked(owner, charge.At, charge.Charge);
    }
}
