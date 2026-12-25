// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using System;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming;

/// <summary>One action on a standing plot: who may, which action, and what follows it. Call under the world lock.</summary>
internal sealed class PlotWork
{
    private readonly ConstructionService _construction;
    private readonly PlotTending _tending;
    private readonly PlotReaping _reaping;
    private readonly WorkedPlot _worked;

    public PlotWork(ConstructionService construction, PlotTending tending, PlotReaping reaping, WorkedPlot worked)
    {
        _construction = construction;
        _tending = tending;
        _reaping = reaping;
        _worked = worked;
    }

    public OpStatus Do(PlayerState state, FarmPlot plot, FarmActionKind action, in HeldTool held)
    {
        if (!_construction.Permissions.CanModify(ConstructionService.OwnerIdOf(state.SourceCharacter.Id), plot.OwnerId))
        {
            return OpStatus.Forbidden;
        }

        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        OpStatus status = action switch
        {
            FarmActionKind.Plant => _tending.Plant(state, plot, held),
            FarmActionKind.Water => _tending.Water(state, plot, held),
            FarmActionKind.Harvest => _reaping.Harvest(state, plot),
            FarmActionKind.Clear => _tending.Clear(plot, held),
            FarmActionKind.None or _ => OpStatus.Invalid,
        };
        if (status == OpStatus.Ok)
        {
            _worked.Record(state, plot, before, harvested: action == FarmActionKind.Harvest);
        }
        else
        {
            _worked.Refused(plot);
        }

        return status;
    }
}
