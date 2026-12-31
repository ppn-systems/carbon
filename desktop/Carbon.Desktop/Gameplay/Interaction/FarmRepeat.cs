// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// Holding the interact key repeats the farm action it started (plant, water or harvest, never clear) on the next plot in
/// reach, one request at a time: the next goes out only once the server answered the last, and a refusal ends the hold.
/// </summary>
/// <param name="terrain">The world around the hero.</param>
/// <param name="construction">What may be built.</param>
/// <param name="inventory">The bag.</param>
internal sealed class FarmRepeat(IWorldTerrainView terrain, IWorldConstructionView construction, IWorldInventoryView inventory)
{
    /// <summary>How long the key is held before the first repeat, so a tap acts once.</summary>
    public const double HoldSeconds = 0.35;

    /// <summary>The shortest time between repeats; four a second is well inside the server's limit on farm actions.</summary>
    public const double IntervalSeconds = 0.25;

    private readonly IWorldTerrainView _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
    private readonly HashSet<(int X, int Y)> _done = new(64);
    private InteractionKind _kind;
    private double? _nextAt;
    private int _answersDue;
    private int _refusedBefore;

    /// <summary>Takes what the key press is about to do; only a plant, water or harvest repeats.</summary>
    public void Begin(in InteractionTarget target)
    {
        this.Stop();
        if (target.Kind is not (InteractionKind.FarmPlant or InteractionKind.FarmWater or InteractionKind.FarmHarvest) ||
            _terrain.Farming.Plots is not { } plots)
        {
            return;
        }

        _kind = target.Kind;
        _answersDue = plots.AnsweredActions + 1;
        _refusedBefore = plots.RefusedActions;
        _ = _done.Add((target.TileX, target.TileY));
    }

    /// <summary>Ends the hold.</summary>
    public void Stop()
    {
        _kind = InteractionKind.None;
        _nextAt = null;
        _done.Clear();
    }

    /// <summary>Sends the next repeat when it is due.</summary>
    /// <param name="held">Whether the interact key is still down.</param>
    /// <param name="now">A monotonic clock in seconds.</param>
    public void Update(bool held, double now)
    {
        if (_kind == InteractionKind.None)
        {
            return;
        }

        if (!held || _terrain.Farming.Plots is not { } plots || plots.RefusedActions != _refusedBefore)
        {
            this.Stop();
            return;
        }

        _nextAt ??= now + HoldSeconds;
        if (now < _nextAt || plots.AnsweredActions < _answersDue)
        {
            return;
        }

        Span<InteractionCandidate> candidates = stackalloc InteractionCandidate[InteractionCollector.MaxCandidates];
        int count = FarmInteraction.Collect(_terrain, construction, inventory, candidates);
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            InteractionTarget target = candidates[i].Target;
            if (target.Kind == _kind && !_done.Contains((target.TileX, target.TileY)))
            {
                candidates[kept++] = candidates[i];
            }
        }

        InteractionTarget next = InteractionTargeting.SelectNearest(_terrain.LocalPlayerInterpolatedPosition, candidates[..kept]);
        // With nothing in reach the hold goes on: walking brings the next plot.
        if (next.Exists && this.Ask(next.TileX, next.TileY))
        {
            _ = _done.Add((next.TileX, next.TileY));
            _answersDue++;
            _nextAt = now + IntervalSeconds;
        }
    }

    // The verb of the run that is held down.
    private bool Ask(int tileX, int tileY) =>
        _kind == InteractionKind.FarmPlant ? _terrain.Farming.TryPlant(tileX, tileY)
        : _kind == InteractionKind.FarmWater ? _terrain.Farming.TryWater(tileX, tileY)
        : _terrain.Farming.TryHarvest(tileX, tileY);
}
