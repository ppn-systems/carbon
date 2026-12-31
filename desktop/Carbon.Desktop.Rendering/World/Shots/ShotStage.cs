// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>
/// The end of the shots of a world: each frame it sees what flies, and a shot that was on the screen and is gone bursts
/// where it was last seen. What vanishes because every figure was forgotten bursts nowhere.
/// </summary>
internal sealed class ShotStage
{
    // How far outside the view a shot still counts as on the screen: its own reach.
    private const float Margin = 12f;

    private readonly ShotMemory _memory = new();
    private readonly ShotBursts _bursts = new();
    private int _forgottenSeen;

    /// <summary>Gets how many bursts play (tests).</summary>
    public int Bursting => _bursts.Count;

    /// <summary>Takes one frame: ages the bursts, then sees the shots and starts the bursts of those that are gone.</summary>
    public void Advance(IWorldTerrainView world, in ViewBounds view, float dt)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world is IFigureForgetting forgetting && forgetting.TimesForgotten != _forgottenSeen)
        {
            _forgottenSeen = forgetting.TimesForgotten;
            this.Forget();
        }

        _bursts.Advance(dt);
        ViewBounds seen = view.Grown(Margin);
        _memory.Look();
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.Kind == EntityKind.Projectile)
            {
                _memory.See(remote.NetworkId, remote.ArchetypeId, remote.Position, remote.Velocity, seen.Holds(remote.Position));
            }
        }

        Span<DepartedShot> gone = stackalloc DepartedShot[ShotMemory.Capacity];
        int count = _memory.TakeGone(gone);
        for (int i = 0; i < count; i++)
        {
            _bursts.Add(in gone[i]);
        }
    }

    /// <summary>Paints the bursts.</summary>
    public void Draw(GeometryBatch batch, List<PointLight> lights, in ShotSettings settings) => _bursts.Draw(batch, lights, in settings);

    /// <summary>Forgets the shots and their bursts, without a burst.</summary>
    public void Forget()
    {
        _memory.Forget();
        _bursts.Forget();
    }
}
