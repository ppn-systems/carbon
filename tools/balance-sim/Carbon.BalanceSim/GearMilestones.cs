// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.BalanceSim;

/// <summary>When each gear tier was affordable, first worn, completed and passed over: the gear rows of the report.</summary>
internal sealed class GearMilestones(GearLadder ladder, CraftPlanner planner, CharacterState state)
{
    private readonly int[] _affordable = new int[ladder.TierCount + 1];
    private readonly int[] _firstPiece = new int[ladder.TierCount + 1];
    private readonly int[] _complete = new int[ladder.TierCount + 1];
    private readonly double[] _completeHours = new double[ladder.TierCount + 1];
    private readonly int[] _skipped = new int[ladder.TierCount + 1];

    /// <summary>Records the first stage at which the wallet and the stock could pay a whole kit at once.</summary>
    public void RecordAffordableKits()
    {
        for (int tier = 1; tier <= ladder.TierCount; tier++)
        {
            if (_affordable[tier] != 0)
            {
                continue;
            }

            List<(uint, long)> kit = [];
            for (int s = 0; s < GearLadder.Slots.Length; s++)
            {
                if (ladder.Kit(tier, s) is { } piece)
                {
                    kit.Add((piece.Id, 1L));
                }
            }

            if (planner.TryPlan(state.Stock, kit, state.Hero.Level, out CraftPlan plan) && plan.Gold <= state.Wallet.Gold)
            {
                _affordable[tier] = state.Hero.Level;
            }
        }
    }

    /// <summary>A slot put on a piece; the tiers it passed without ever wearing them count as skipped.</summary>
    /// <param name="tier">Tier of the piece.</param>
    /// <param name="previousBest">Best tier the slot had worn before.</param>
    public void PieceWorn(int tier, int previousBest)
    {
        for (int skipped = previousBest + 1; skipped < tier; skipped++)
        {
            _skipped[skipped]++;
        }

        if (_firstPiece[tier] == 0)
        {
            _firstPiece[tier] = state.Hero.Level;
        }
    }

    /// <summary>The kit changed: every tier that all slots have reached is complete.</summary>
    /// <param name="lowestBest">Lowest of the best tiers each slot has reached.</param>
    public void KitChanged(int lowestBest)
    {
        for (int tier = 1; tier <= lowestBest; tier++)
        {
            if (_complete[tier] == 0)
            {
                _complete[tier] = state.Hero.Level;
                _completeHours[tier] = state.Seconds / 3600d;
            }
        }
    }

    /// <summary>Gets the report row of a tier.</summary>
    /// <param name="tier">Tier.</param>
    /// <param name="forgeTargetLevel">Level at which the weapon reached the forge target.</param>
    /// <param name="fullEnchantLevel">Level at which the weapon was fully enchanted.</param>
    /// <returns>Row.</returns>
    public GearTierRow Row(int tier, int forgeTargetLevel, int fullEnchantLevel) => new(
        tier, ladder.RequiredLevel[tier], ladder.BandEnd(tier), _affordable[tier], _firstPiece[tier], _complete[tier], _completeHours[tier], _skipped[tier], forgeTargetLevel, fullEnchantLevel);
}
