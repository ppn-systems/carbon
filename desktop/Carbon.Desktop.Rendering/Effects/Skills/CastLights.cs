// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The light each cast in sight gives at its caster's hand (<see cref="CastFlash"/>).</summary>
internal static class CastLights
{
    public static void Collect(List<PointLight> lights, IWorldTerrainView terrain, IWorldCombatView combat)
    {
        ActionState own = combat.Pose.Action;
        if (own.IsActive)
        {
            Add(lights, own.Kind, own.Progress, terrain.LocalPlayerInterpolatedPosition, own.AimDirection);
        }

        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView other = remotes[i];
            if (other.AttackAnimRemaining > 0f && other.AttackAnimDuration > 0f)
            {
                Add(lights, other.ActiveActionKind, 1f - (other.AttackAnimRemaining / other.AttackAnimDuration), other.Position, other.FacingDirection);
            }
        }
    }

    private static void Add(List<PointLight> lights, ActionAnimationKind kind, float progress, Vector2 origin, Vector2 aim)
    {
        if (ActionVfxRenderer.MoteColour(kind) is not ColorRgba colour)
        {
            return;
        }

        float strength = new CastFlash(progress * ActionDurations.Seconds(kind)).Light;
        if (strength > 0f)
        {
            lights.Add(new PointLight(CastFlash.Hand(origin, aim), CastFlash.LightRadius, colour, strength));
        }
    }
}
