// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary><c>anim_waiting_1.bmp</c> and <c>anim_waiting_2.bmp</c>: the two small acts of each build (prompt 340, D7).</summary>
internal sealed class WaitingSheet : IShowcaseSheet
{
    public void Draw(SheetSurface surface)
    {
        for (int act = 0; act < 2; act++)
        {
            Page(surface, act);
        }
    }

    private static void Page(SheetSurface surface, int act) =>
        MotionGrid.Page(
            surface,
            string.Create(CultureInfo.InvariantCulture, $"WAITING: SMALL ACT {act + 1} OF EACH BUILD"),
            string.Create(CultureInfo.InvariantCulture, $"anim_waiting_{act + 1}.bmp"),
            col => string.Create(CultureInfo.InvariantCulture, $"{col}/7"),
            (build, col) =>
            {
                CompiledVectorRig rig = MotionFigures.Rig(surface, build);
                ReadOnlySpan<CompiledVectorAnimation> acts = rig.Build!.Acts;
                return new MotionGrid.Figure(rig, Direction8.East, "idle", 0f, new RigPoseLayers
                {
                    Gesture = acts[act % acts.Length],
                    GestureTime = col / 7f,
                    GestureWeight = 1f,
                });
            });
}
