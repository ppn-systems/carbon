// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>How a prop looks under the last blow on it: where trunk and crown are pushed, its flash and its glint.</summary>
internal static class StruckPropLook
{
    private const float ShineSeconds = 0.08f;
    private const float SteadyShine = 0.5f;

    /// <summary>Gets the white of a struck prop, fading over its time of motion.</summary>
    public static float Flash(in PropHitState hit, ImpactFeelOptions feel) =>
        hit.ShakeTimer > 0f ? feel.ScaleFlash(hit.ShakeTimer / PropImpactPresenter.ShakeSeconds * 0.72f) : 0f;

    /// <summary>Gets the look of a standing prop.</summary>
    /// <param name="prop">The prop as it stands.</param>
    /// <param name="struck">Whether a blow on it is still told.</param>
    /// <param name="hit">That blow.</param>
    /// <param name="feel">The player's feel options.</param>
    /// <param name="plain">Whether the preset draws nothing that moves under a blow (Low).</param>
    /// <param name="artPixel">The side of an art pixel in world units.</param>
    public static StruckLook Of(in MapProp prop, bool struck, in PropHitState hit, ImpactFeelOptions feel, bool plain, float artPixel)
    {
        bool mineral = prop.Category == PropCategory.Mineral;
        bool steadyShine = mineral && feel.ReduceFlashes && PropDamage.StageOf(in prop) > 0;
        StruckLook look = new(Vector2.Zero, 0f, 0f, 1f, steadyShine ? SteadyShine : 0f);
        if (!struck || hit.ShakeTimer <= 0f)
        {
            return look;
        }

        float age = PropImpactPresenter.ShakeSeconds - hit.ShakeTimer;
        look = look with { HitFlash = Flash(in hit, feel) };
        if (mineral && !feel.ReduceFlashes && age < ShineSeconds)
        {
            look = look with { Shine = 1f };
        }

        if (feel.ReduceMotion || plain)
        {
            return look;
        }

        float step = PropStrikeMotion.CellWidth(artPixel) * hit.Away;
        if (mineral)
        {
            return look with { Trunk = new Vector2(PropStrikeMotion.RockCells(age) * step, 0f) };
        }

        if (MapProp.IsTree(prop.Type))
        {
            float trunk = PropStrikeMotion.TrunkCells(age) * step;
            return look with { Trunk = new Vector2(trunk, 0f), CrownX = PropStrikeMotion.CrownCells(age) * step };
        }

        return look with { ScaleY = PropStrikeMotion.BushScaleY(age) };
    }
}
