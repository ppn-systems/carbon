// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Actors.Badges;

/// <summary>
/// The light of the keeper's own fire (ADR-227 D10). Its lair has no torch to be counted on, so the fire it carries shows
/// it, and as a blow winds up the fire runs into the ground the blow will reach, so the zone reads beyond the hero's lantern.
/// </summary>
internal static class KeeperFireLight
{
    private const float BodyRadius = 150f;
    private const float BodyIntensity = 0.4f;
    private const float GlowShare = 1.6f;
    private const float RaisedIntensity = 0.55f;
    private const float LandingRise = 0.35f;

    // Added straight onto the picture, as without a light map, the fire would lie on all it lights like a veil.
    private const float UnveiledShare = 0.35f;

    private static readonly Vector2 s_chest = new(0f, -40f);
    private static readonly ColorRgba s_fire = new(255, 168, 96);

    /// <summary>Adds the light of every keeper in view; weaker where there is no <paramref name="lightMap"/>.</summary>
    public static void Collect(List<PointLight> lights, IReadOnlyList<RemoteEntityView> seen, bool lightMap)
    {
        ArgumentNullException.ThrowIfNull(lights);
        ArgumentNullException.ThrowIfNull(seen);
        for (int i = 0; i < seen.Count; i++)
        {
            RemoteEntityView remote = seen[i];
            if (remote.Kind == EntityKind.Monster && remote.ArchetypeId == RootFireKeeper.ArchetypeId)
            {
                Add(lights, remote.Position, remote.Attack, lightMap);
            }
        }
    }

    /// <summary>Adds the light of one keeper standing at <paramref name="foot"/>.</summary>
    public static void Add(List<PointLight> lights, Vector2 foot, in AttackPhaseView attack, bool lightMap)
    {
        ArgumentNullException.ThrowIfNull(lights);
        float share = lightMap ? 1f : UnveiledShare;
        lights.Add(new PointLight(foot + s_chest, BodyRadius, s_fire, BodyIntensity * share, Coreless: true));
        if (!attack.IsActive || attack.Phase is not (AttackPhase.Windup or AttackPhase.Active))
        {
            return;
        }

        // A circle cast at a spot lies there; a slam, a swing and a cone spread from the keeper.
        bool aimed = !attack.IsSlam && attack.AttackKind == AttackKind.Spell && attack.Shape == AttackAreaShape.Circle;
        float rise = attack.Phase == AttackPhase.Windup ? Math.Clamp(attack.PhaseProgress, 0f, 1f) : 1f;
        lights.Add(new PointLight(
            aimed ? attack.Target : foot, attack.AreaRadius * GlowShare, s_fire, (RaisedIntensity + (LandingRise * rise)) * share,
            Coreless: true));
    }
}
