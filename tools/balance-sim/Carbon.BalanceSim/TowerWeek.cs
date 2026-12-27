// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Currency;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;

namespace Carbon.BalanceSim;

/// <summary>
/// The challenge tower of a week: the milestones whose boss floor the hero of the moment clears in time pay once a week.
/// A milestone reached for the first time costs the climb of its floors, and a week that pays costs one claim.
/// </summary>
internal sealed class TowerWeek(BalanceContent content, BalanceProfile profile, CharacterState state, TowerFloorClock clock)
{
    private int _week = -1;

    /// <summary>Gets the highest floor cleared.</summary>
    public int HighestCleared { get; private set; }

    /// <summary>Claims the milestones of a week the hero has not yet claimed.</summary>
    public void Collect()
    {
        int week = (int)(state.Seconds / (profile.HoursPerWeek * 3600d));
        if (week <= _week || content.Economy.Tower is not { } table)
        {
            return;
        }

        _week = week;
        bool paid = false;
        for (int i = 0; i < TowerRules.MilestoneCount; i++)
        {
            int floor = (i + 1) * TowerRules.MilestoneFloors;
            TowerBand band = table.Bands[i];
            int level = table.GetLevel(floor);
            double boss = clock.BossFloor(state.Hero, band, level);
            if (!TowerFloorClock.IsInTime(boss, table.FloorSeconds))
            {
                break;
            }

            if (floor > this.HighestCleared)
            {
                state.SpendOnSource(boss + ((TowerRules.MilestoneFloors - 1) * (clock.WaveFloor(state.Hero, band, level) + table.BreakSeconds)));
                this.HighestCleared = floor;
            }

            this.Pay(band);
            paid = true;
        }

        if (paid)
        {
            state.SpendOnSource(profile.BountyTripSeconds);
        }
    }

    private void Pay(TowerBand band)
    {
        _ = state.Wallet.TryCredit(CurrencyKind.Gold, band.Gold, CurrencyReason.Tower, ++state.Tick);
        foreach (TowerReward reward in band.Items)
        {
            state.Stock.Obtain(reward.ItemId, reward.Count);
        }
    }
}
