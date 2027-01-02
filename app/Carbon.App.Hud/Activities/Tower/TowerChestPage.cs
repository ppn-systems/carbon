// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Views;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Items.Tower;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>
/// What passing one floor brings, read out of the heights the server sent: the gold, and of the chest of that floor, or of
/// the next one when the floor has none, the gems it holds for certain and what else may be in it. No chance is known here.
/// </summary>
internal readonly struct TowerChestPage
{
    private TowerChestPage(int chestFloor, int gold, int picks, ReadOnlyMemory<TowerItemWire> sure, ReadOnlyMemory<TowerItemWire> drawn)
    {
        this.ChestFloor = chestFloor;
        this.Gold = gold;
        this.Picks = picks;
        this.Sure = sure;
        this.Drawn = drawn;
    }

    /// <summary>Gets the floor whose chest is told.</summary>
    public int ChestFloor { get; }

    /// <summary>Gets the gold the floor itself pays, its chest included when it has one.</summary>
    public int Gold { get; }

    /// <summary>Gets how many things are drawn from the chest.</summary>
    public int Picks { get; }

    /// <summary>Gets the gems one of which the chest holds for certain; empty below a tenth floor.</summary>
    public ReadOnlyMemory<TowerItemWire> Sure { get; }

    /// <summary>Gets what else the chest may hold.</summary>
    public ReadOnlyMemory<TowerItemWire> Drawn { get; }

    public static TowerChestPage Of(in TowerView view, int floor)
    {
        int chestFloor = Math.Min(TowerRules.HighestNamedFloor, (floor + TowerRules.ChestFloors - 1) / TowerRules.ChestFloors * TowerRules.ChestFloors);
        ReadOnlySpan<TowerHeightWire> heights = view.Heights.Span;
        int own = 0;
        int chest = 0;
        int start = 0;
        int chestStart = 0;
        for (int i = 0; i < heights.Length; i++)
        {
            if (heights[i].FromFloor <= floor)
            {
                own = i;
            }

            if (heights[i].FromFloor <= chestFloor)
            {
                chest = i;
                chestStart = start;
            }

            start += heights[i].Items;
        }

        if (heights.IsEmpty)
        {
            return default;
        }

        TowerHeightWire held = heights[chest];
        ReadOnlyMemory<TowerItemWire> items = view.ChestItems;
        int count = Math.Clamp(held.Items, 0, Math.Max(0, items.Length - chestStart));
        int sure = Math.Min(held.SureGems, count);
        bool gem = TowerRules.HasSureGem(chestFloor);
        return new TowerChestPage(
            chestFloor,
            heights[own].Gold + (floor == chestFloor ? heights[own].ChestGold : 0),
            held.Picks,
            gem ? items.Slice(chestStart, sure) : default,
            items.Slice(chestStart + sure, count - sure));
    }
}
