// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Farming.Plots;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Farming;
using Carbon.Items.Containers;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming.Harvesting;

/// <summary>Planting, watering and clearing a plot with what the hand holds. Call under the world lock.</summary>
internal sealed class PlotTending
{
    private readonly FieldClimate _climate;

    public PlotTending(FieldClimate climate) => _climate = climate;

    public OpStatus Plant(PlayerState state, FarmPlot plot, in HeldTool held)
    {
        if (!plot.TakesSeed)
        {
            return OpStatus.Conflict;
        }

        if (!_climate.Rules.TryGetCropOfSeed(held.Code, out CropKind crop))
        {
            return OpStatus.Invalid;
        }

        if (!state.IsCreative)
        {
            ItemSlot seeds = held.Stack;
            state.Inventory.SetSlot(held.SlotIndex, seeds.Quantity > 1 ? seeds with { Quantity = seeds.Quantity - 1 } : ItemSlot.Empty);
        }

        _ = plot.Plant(crop, _climate.Now());
        return OpStatus.Ok;
    }

    public OpStatus Water(PlayerState state, FarmPlot plot, in HeldTool held)
    {
        if (!string.Equals(held.Code, _climate.Rules.WateringCan, StringComparison.Ordinal) || held.Stack.Durability < 1f)
        {
            return OpStatus.Invalid;
        }

        if (!plot.Water(_climate.Now()))
        {
            return OpStatus.Conflict; // Wet already: the water stays in the can.
        }

        if (!state.IsCreative)
        {
            // The durability of the can is the water in it; an empty can stays in the bag.
            state.Inventory.SetSlot(held.SlotIndex, held.Stack with { Durability = held.Stack.Durability - 1f });
        }

        return OpStatus.Ok;
    }

    public OpStatus Clear(FarmPlot plot, in HeldTool held) =>
        !string.Equals(held.Code, _climate.Rules.Hoe, StringComparison.Ordinal) ? OpStatus.Invalid
        : plot.Clear(_climate.Now()) ? OpStatus.Ok
        : OpStatus.NotFound;
}
