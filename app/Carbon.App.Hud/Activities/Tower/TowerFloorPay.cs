// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Views;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Items.Tower;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>
/// What passing one floor brings, read out of the heights the server sent: its gold, and the bags of that floor, or of the
/// next fifth floor when it has none. What a bag holds is not known here.
/// </summary>
/// <param name="ChestFloor">The floor whose bags are told.</param>
/// <param name="Gold">The gold the floor itself pays, its chest gold included when it has a chest.</param>
/// <param name="Bag">The bag of <paramref name="ChestFloor"/>, or 0 while nothing is known.</param>
/// <param name="GemBag">The gem bag besides, or 0 below a tenth floor.</param>
internal readonly record struct TowerFloorPay(int ChestFloor, int Gold, uint Bag, uint GemBag)
{
    /// <summary>Reads the pay of <paramref name="floor"/> out of <paramref name="view"/>.</summary>
    public static TowerFloorPay Of(in TowerView view, int floor)
    {
        int chestFloor = Math.Min(TowerRules.HighestNamedFloor, (floor + TowerRules.ChestFloors - 1) / TowerRules.ChestFloors * TowerRules.ChestFloors);
        ReadOnlySpan<TowerHeightWire> heights = view.Heights.Span;
        TowerHeightWire own = default;
        TowerHeightWire chest = default;
        for (int i = 0; i < heights.Length; i++)
        {
            if (heights[i].FromFloor <= floor)
            {
                own = heights[i];
            }

            if (heights[i].FromFloor <= chestFloor)
            {
                chest = heights[i];
            }
        }

        int gold = own.Gold + (floor == chestFloor ? own.ChestGold : 0);
        return new TowerFloorPay(chestFloor, gold, chest.Bag, TowerRules.HasSureGem(chestFloor) ? chest.GemBag : 0U);
    }
}
