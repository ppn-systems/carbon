// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.App.Rendering.World.Actors.Badges;

/// <summary>
/// How high a beast of the lava rides in it at this moment: a slow rise and dip, rearing up a little before a slam, and
/// not sunk at all while its hidden pose already holds it under. A pure function of the view and time; allocation-free.
/// </summary>
internal static class LavaSwim
{
    private const float SlamRise = 0.2f;
    private const float Bob = 0.9f;
    private const float BobPace = 2.1f;
    private const float EmergeLasts = 0.5f;
    private const float SinkSeconds = 0.9f;

    /// <summary>The state of a dying one <paramref name="seconds"/> after its death: on down until nothing of it is left.</summary>
    public static WadingRenderer.Wade Sinking(in WadingRenderer.Wade wade, float seconds, float bodyHeight)
    {
        if (!wade.Swims)
        {
            return wade;
        }

        float under = Math.Clamp(seconds / SinkSeconds, 0f, 1f);
        return wade with { Sink = wade.Sink + ((bodyHeight - wade.Sink) * under) };
    }

    /// <summary>
    /// Gets the clip a swimmer shows for <paramref name="clip"/>: none that lifts its legs, which nobody sees in lava.
    /// A slam is told by the body rising and falling back.
    /// </summary>
    public static string Clip(in WadingRenderer.Wade wade, string clip) =>
        wade.Swims && clip is "walk" or "attack_slam" or "attack_leap" ? "idle" : clip;

    public static WadingRenderer.Wade Posed(in WadingRenderer.Wade wade, in RemoteEntityView view, float time, bool still)
    {
        if (!wade.Swims)
        {
            return wade;
        }

        if ((view.VisualEffects & ActorVisualEffectMask.Hidden) != 0)
        {
            return wade with { Sink = 0f };
        }

        float sink = wade.Sink * Math.Clamp(view.EmergeSeconds / EmergeLasts, 0f, 1f);
        AttackPhaseView attack = view.Attack;
        bool slam = attack.IsActive && attack.IsSlam;
        if (slam && attack.Phase == AttackPhase.Windup)
        {
            sink *= 1f - (SlamRise * attack.PhaseProgress);
        }
        else if (!still)
        {
            sink += Bob * MathF.Sin((time * BobPace) + (view.NetworkId % 7));
        }

        return wade with { Sink = sink, Splash = slam && attack.Phase is AttackPhase.Travel or AttackPhase.Active };
    }
}
