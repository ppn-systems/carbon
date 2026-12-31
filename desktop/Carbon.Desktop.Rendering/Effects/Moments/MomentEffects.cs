// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Rendering.Effects.Moments;

/// <summary>
/// Plays the breakthroughs of the world: <see cref="BreakthroughWatch"/> says who, <see cref="BreakthroughMoment"/> says
/// what at which age, <see cref="BreakthroughPainter"/> paints it, and each one lights the ground around it.
/// </summary>
internal sealed class MomentEffects
{
    /// <summary>Gets the breakthroughs in play.</summary>
    public BreakthroughWatch Breakthroughs { get; } = new();

    /// <summary>Gets or sets the ReduceMotion setting.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets or sets the ReduceFlashes setting.</summary>
    public bool ReduceFlashes { get; set; }

    private bool _low;

    /// <summary>Ages the moments, paints what lies under the figures and adds the lights.</summary>
    public void DrawGround(GeometryBatch batch, IWorldTerrainView terrain, IWorldCombatView combat, bool low, List<PointLight> lights, float frameDt)
    {
        ArgumentNullException.ThrowIfNull(batch);
        _low = low;
        PowerRealmConfig? realms = combat.Progression?.Current?.PowerRealms;
        this.Watch(terrain, combat, realms, frameDt);
        for (int i = 0; i < this.Breakthroughs.Count; i++)
        {
            (float age, Vector2 position, ColorRgba accent) = this.Breakthroughs[i];
            BreakthroughMoment moment = this.At(age);
            PixelSurface surface = new(batch);
            BreakthroughPainter.Ground(ref surface, in moment, position, accent);
            if (moment.Light > 0f)
            {
                lights.Add(new PointLight(position, BreakthroughMoment.LightRadius, accent, moment.Light));
            }
        }
    }

    /// <summary>Paints what rises over the figures.</summary>
    public void DrawAir(GeometryBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < this.Breakthroughs.Count; i++)
        {
            (float age, Vector2 position, ColorRgba accent) = this.Breakthroughs[i];
            BreakthroughMoment moment = this.At(age);
            PixelSurface surface = new(batch);
            BreakthroughPainter.Air(ref surface, in moment, position, accent);
        }
    }

    private void Watch(IWorldTerrainView terrain, IWorldCombatView combat, PowerRealmConfig? realms, float frameDt)
    {
        BreakthroughWatch watch = this.Breakthroughs;
        watch.Age(frameDt);
        if (realms is null || realms.Tiers.Count == 0)
        {
            return;
        }

        watch.See(BreakthroughWatch.Hero, combat.LocalPlayerPower, terrain.LocalPlayerInterpolatedPosition, realms);
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView other = remotes[i];
            if (other.Kind == EntityKind.Player)
            {
                watch.See(other.NetworkId, other.Power, other.Position, realms);
            }
        }

        watch.Forget();
    }

    private BreakthroughMoment At(float age) => new(age, this.ReduceMotion, this.ReduceFlashes, _low);
}
