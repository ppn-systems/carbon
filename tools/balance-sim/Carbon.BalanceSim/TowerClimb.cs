// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Economy.Currency;
using Carbon.Economy.Bags;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;

namespace Carbon.BalanceSim;

/// <summary>
/// The challenge tower (ADR-225): once a week the hero climbs on from the highest fifth floor passed, a few new floors at
/// most, none of them within a chest's worth of levels of their own stage, and as far as the floors fall in time. Each
/// floor passed for the first time pays, and the fighting costs its time; the keeper stands in Skyhaven, so no trip is
/// charged on top.
/// </summary>
internal sealed class TowerClimb(BalanceContent content, BalanceProfile profile, CharacterState state, TowerFloorClock clock)
{
    // An evening's climb: a chest's worth of new floors and one more. A hero who comes back far stronger does not climb it all at once.
    private const int NewFloorsAVisit = TowerRules.ChestFloors + 1;

    // A visit is no fight for one's life: the hero stops at floors they pass with room to spare.
    internal const int LevelsInHand = TowerRules.ChestFloors;

    private readonly Dictionary<uint, double> _partial = [];
    private int _week = -1;

    /// <summary>Gets the highest floor passed.</summary>
    public int HighestCleared { get; private set; }

    /// <summary>Climbs as far as the hero of the moment gets, once a week.</summary>
    public void Collect()
    {
        int week = (int)(state.Seconds / (profile.HoursPerWeek * 3600d));
        if (week <= _week || content.Economy.Tower is not { } table)
        {
            return;
        }

        _week = week;
        int floor = TowerRules.HighestStart(this.HighestCleared);
        double seconds = 0d;
        int last = Math.Min(TowerRules.HighestNamedFloor, this.HighestCleared + NewFloorsAVisit);
        bool paid = false;
        while (floor <= last && (floor <= this.HighestCleared || TowerRules.LevelOf(floor) <= state.Hero.Level - LevelsInHand))
        {
            double fight = clock.Floor(state.Hero, table, floor);
            if (!TowerFloorClock.IsInTime(fight, table.FloorSeconds))
            {
                break;
            }

            seconds += fight + table.BreakSeconds;
            if (floor > this.HighestCleared)
            {
                this.HighestCleared = floor;
                this.Pay(table.PayOf(floor));
                paid = true;
            }

            floor++;
        }

        if (paid)
        {
            state.SpendOnSource(seconds);
        }
    }

    private void Pay(TowerPay pay)
    {
        _ = state.Wallet.TryCredit(CurrencyKind.Gold, pay.Gold, CurrencyReason.Tower, ++state.Tick);
        foreach (TowerReward reward in pay.Items)
        {
            // The hero opens every bag at once and gets its mean: parts of a thing add up to whole ones.
            if (!content.Economy.Bags.TryGet(reward.ItemId, out ItemBag? bag))
            {
                state.Stock.Obtain(reward.ItemId, reward.Count);
                continue;
            }

            int total = bag.Contents.Sum(static line => line.Weight);
            foreach (ItemBagLine line in bag.Contents)
            {
                double each = (double)reward.Count * bag.Picks * line.Weight / total / line.Items.Count * (line.Min + line.Max) / 2d;
                foreach (uint item in line.Items)
                {
                    double owed = _partial.GetValueOrDefault(item) + each;
                    int whole = (int)owed;
                    _partial[item] = owed - whole;
                    if (whole > 0)
                    {
                        state.Stock.Obtain(item, whole);
                    }
                }
            }
        }
    }
}
