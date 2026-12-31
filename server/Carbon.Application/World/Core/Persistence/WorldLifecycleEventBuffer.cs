// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;

namespace Carbon.Application.World.Core.Persistence;

/// <summary>
/// Tracks night/blood-moon transition edges and double-buffers domain <see cref="WorldLifecycleEvent"/>s so they can
/// be queued under the world gate and dispatched safely after the lock releases (ADR-069).
/// </summary>
internal sealed class WorldLifecycleEventBuffer
{
    private List<WorldLifecycleEvent> _pending = new(4);
    private List<WorldLifecycleEvent> _dispatch = new(4);
    private bool _wasNight;
    private bool _wasBloodMoon;

    public void RecordTimeTransitions(string worldId, bool isNight, bool isBloodMoon, bool hasObserver)
    {
        if (hasObserver)
        {
            if (!_wasNight && isNight)
            {
                _pending.Add(new WorldLifecycleEvent(WorldLifecycleEventKind.NightStarted, worldId, IsNight: true, IsBloodMoon: isBloodMoon));
            }

            if (!_wasBloodMoon && isBloodMoon)
            {
                _pending.Add(new WorldLifecycleEvent(WorldLifecycleEventKind.BloodMoonStarted, worldId, IsNight: isNight, IsBloodMoon: true));
            }
        }

        _wasNight = isNight;
        _wasBloodMoon = isBloodMoon;
    }

    public void Enqueue(in WorldLifecycleEvent worldEvent) => _pending.Add(worldEvent);

    public void SwapBuffers()
    {
        (_dispatch, _pending) = (_pending, _dispatch);
        _pending.Clear();
    }

    public void DrainAndDispatch(IWorldLifecycleObserver? observer)
    {
        if (observer is null || _dispatch.Count == 0)
        {
            _dispatch.Clear();
            return;
        }

        for (int i = 0; i < _dispatch.Count; i++)
        {
            WorldLifecycleEvent ev = _dispatch[i];
            observer.OnWorldEvent(in ev);
        }

        _dispatch.Clear();
    }
}
