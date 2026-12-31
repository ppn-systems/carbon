// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Maps.Data;
using Carbon.Maps.Props;

namespace Carbon.BalanceSim;

/// <summary>
/// The veins of the profile with what an hour at each gives: props finished an hour times the yield of
/// <c>props.json</c>, and for a tree the yield of its mature stage, as the harvest table holds none for trees.
/// </summary>
internal sealed class VeinField
{
    private readonly List<Vein> _veins = [];

    public VeinField(BalanceContent content, BalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(profile);
        foreach (VeinRate rate in profile.Veins)
        {
            if (!content.Harvest.TryGet(rate.Prop, out PropHarvestRule rule))
            {
                throw new InvalidDataException($"props.json has no harvest entry for '{rate.Prop}'.");
            }

            int yield = MapProp.IsTree(rate.Prop) ? content.Trees.MatureYield : rule.Quantity;
            _veins.Add(new Vein(rule.ItemCode, rate.MinLevel, rate.VeinsPerHour * yield, MapProp.CategoryOf(rate.Prop) == PropCategory.Mineral));
        }
    }

    /// <summary>Gets the veins, in the order of the profile.</summary>
    public IReadOnlyList<Vein> Veins => _veins;
}
