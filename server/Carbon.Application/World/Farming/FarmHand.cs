// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Farming;
using System.Threading;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Farming;

/// <summary>
/// The work of a hand on a tile (ADR-103): plants, waters, harvests or clears the plot there with the held item, or fills
/// the can. A refused request changes nothing. Takes the world lock.
/// </summary>
internal sealed class FarmHand
{
    private readonly Lock _gate;
    private readonly HandReach _reach;
    private readonly HeldItems _held;
    private readonly FieldPlots _plots;
    private readonly PlotWork _work;
    private readonly WateringCanFill _can;

    public FarmHand(Lock gate, HandReach reach, HeldItems held, FieldPlots plots, PlotWork work, WateringCanFill can)
    {
        _gate = gate;
        _reach = reach;
        _held = held;
        _plots = plots;
        _work = work;
        _can = can;
    }

    /// <summary>Gets the command that does an action on the tick, or the default for none.</summary>
    public static WorldCommandKind CommandOf(FarmActionKind action) => action switch
    {
        FarmActionKind.Plant => WorldCommandKind.FarmPlant,
        FarmActionKind.Water => WorldCommandKind.FarmWater,
        FarmActionKind.Harvest => WorldCommandKind.FarmHarvest,
        FarmActionKind.Clear => WorldCommandKind.FarmClear,
        FarmActionKind.None or _ => default,
    };

    public OpStatus Act(ulong connectionId, FarmActionKind action, int tileX, int tileY)
    {
        lock (_gate)
        {
            OpStatus status = _reach.Check(connectionId, tileX, tileY, out PlayerState state);
            if (status != OpStatus.Ok)
            {
                return status;
            }

            HeldTool held = _held.Of(state);
            if (!_plots.TryGetStanding(tileX, tileY, out FarmPlot plot))
            {
                return action == FarmActionKind.Water ? _can.Fill(state, held, tileX, tileY) : OpStatus.NotFound;
            }

            // Filling a can asks distance alone; work on a plot asks what stands between too.
            return _reach.Touches(connectionId, tileX, tileY) ? _work.Do(state, plot, action, held) : OpStatus.OutOfRange;
        }
    }
}
