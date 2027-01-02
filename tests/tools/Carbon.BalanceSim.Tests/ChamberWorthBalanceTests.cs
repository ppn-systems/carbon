// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Economy.Chests;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>ADR-228 D11: what lies behind a cracked wall is worth less than a miner's share of a motherlode.</summary>
public sealed class ChamberWorthBalanceTests
{
    // At most four stones, of which at most one is a great rock.
    private const int MostStones = 4;

    // A cache fills with one to three stacks.
    private const double MeanCacheStacks = 2d;

    private static readonly BalanceContent s_content = BalanceContent.LoadFromDirectory(BalanceContent.FindConfigDirectory(AppContext.BaseDirectory));

    [Fact]
    public void RichestChamber_WithItsCache_IsWorthLessThanAShareOfAMotherlode()
    {
        int shareVeins = s_content.Economy.Treasure!.Settings.Motherlode.ShareVeins;
        GreatRockRow[] rocks = [.. GreatRockRewardModel.Measure(s_content, new BalanceProfile())];
        int judged = 0;

        foreach (GreatRockRow rock in rocks)
        {
            foreach (MineRow mine in MineCatalog.Shipped.Rows)
            {
                MineOreTable ores = mine.OresAt(rock.MinTier);
                if (ores.Motherlode == MapPropKind.None)
                {
                    continue;
                }

                double cache = MeanCacheStacks * StackWorth(s_content.Economy.Treasure.MineLoot.For(rock.MinTier, 0d).Cache);
                double vein = VeinWorth(ores.ChamberOre);
                double chamber = ((MostStones - 1) * vein) + Math.Max(vein, rock.TableWorth) + cache;
                double lode = MotherlodeStages.Count * shareVeins * VeinWorth(ores.Motherlode);

                chamber.Should().BeLessThan(lode, $"a chamber of tier {rock.MinTier} stays under its motherlode");
                judged++;
            }
        }

        judged.Should().BePositive("some band has a motherlode");
    }

    private static double VeinWorth(MapPropKind ore)
    {
        s_content.Harvest.TryGet(ore, out PropHarvestRule rule).Should().BeTrue();
        return rule.Quantity * Price(s_content.Economy.Items.ResolveId(rule.ItemCode));
    }

    private static double StackWorth(ChestLootPool pool) =>
        pool.Entries.Sum(e => (double)e.Weight / pool.TotalWeight * (e.Min + e.Max) / 2d * Price(e.Item.Id));

    private static double Price(uint item) => s_content.Economy.Prices.GetMaxSellPrice(item);
}
