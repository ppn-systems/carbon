// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary><c>anim_transitions.bmp</c>: each clip change as a hard cut and as a cross-fade.</summary>
internal sealed class TransitionSheet : IShowcaseSheet
{
    // (from clip, to clip, label): each transition is drawn twice, as a hard cut and through FigureAnimator.
    private static readonly (string From, string To, string Label)[] s_transitions =
    [
        ("idle", "walk", "idle > walk"),
        ("walk", "slash_fore", "walk > slash"),
        ("slash_fore", "idle", "slash > idle"),
    ];

    private const int SwitchColumn = 2;

    public void Draw(SheetSurface surface)
    {
        if (surface.Art.DefaultCharacterRig is not { } hero)
        {
            return;
        }

        AnimationGrid.Begin(surface, s_transitions.Length * 2);
        for (int row = 0; row < s_transitions.Length * 2; row++)
        {
            (string from, string to, _) = s_transitions[row / 2];
            bool blended = row % 2 == 1;
            FigureAnimator tracker = new();
            for (int col = 0; col < AnimationGrid.Columns; col++)
            {
                float t = col * AnimationGrid.TransitionDt;
                bool switched = col >= SwitchColumn;
                string clip = switched ? to : from;
                (float time, bool norm) = TransitionClipTime(hero, clip, switched ? t - (SwitchColumn * AnimationGrid.TransitionDt) : t,
                    ending: !switched);
                RigPoseLayers layers = tracker.Show(1UL, hero, clip, time, norm, t);
                Vector2 foot = AnimationGrid.CellFoot(row, col);
                surface.Geometry.FillCircle(foot + new Vector2(1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                VectorRigRenderer.DrawEntityRig(surface.Geometry, hero, foot, Direction8.East, clip, time, norm,
                    targetHeightOverride: AnimationGrid.RigHeight,
                    layers: blended ? layers : default);
            }
        }

        surface.Geometry.End();
        AnimationGrid.End(surface, "CLIP TRANSITIONS AT 30 FPS: HARD CUT VS CROSS-FADE (SWITCH AT FRAME 2)", s_transitions.Length * 2,
            row => s_transitions[row / 2].Label + (row % 2 == 1 ? ", fade" : ", cut"),
            col => string.Create(CultureInfo.InvariantCulture, $"frame {col}"), "anim_transitions.bmp");
    }

    // One-shot clips (attacks) play normalized over their own duration; an attack that is the clip being left is shown
    // finishing, so it reaches its last pose on the switch frame.
    private static (float Time, bool Normalized) TransitionClipTime(CompiledVectorRig rig, string clip, float t, bool ending)
    {
        if (!rig.TryGetAnimation(clip, out CompiledVectorAnimation? anim) || anim.Loop)
        {
            return (0.3f + t, false);
        }

        float progress = ending ? 1f - ((SwitchColumn - 1) * AnimationGrid.TransitionDt / anim.Duration) + (t / anim.Duration) : t / anim.Duration;
        return (Math.Clamp(progress, 0f, 1f), true);
    }
}
