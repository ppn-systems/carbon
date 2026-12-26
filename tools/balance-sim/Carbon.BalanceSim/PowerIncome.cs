// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.BalanceSim;

/// <summary>The Power and Potential a reward brings, as the server grants them: as much of one as of the other.</summary>
internal sealed class PowerIncome(CharacterState state, Training training)
{
    /// <summary>Grants a reward.</summary>
    /// <param name="amount">Power (SM).</param>
    public void Grant(ulong amount)
    {
        if (amount == 0UL)
        {
            return;
        }

        state.Hero.Power = state.Hero.Power <= ulong.MaxValue - amount ? state.Hero.Power + amount : ulong.MaxValue;
        training.Receive(amount);
    }
}
