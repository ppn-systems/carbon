// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Animation.Directions;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary>
/// <c>anim_hurt.bmp</c> and <c>anim_hurt_2.bmp</c>: each figure struck from the front and from behind (prompt 340, D8), as
/// the world poses it, at equal steps after the hit.
/// </summary>
internal sealed class HurtSheet : IShowcaseSheet
{
    private const float Tick = 1f / 120f;
    private const float Step = 0.04f;

    // Rig id 0 is the hero; a boss gives way by 40 %.
    private static readonly (ushort Rig, string Label, bool Boss, bool Behind, bool Black)[] s_first =
    [
        (WorldActorCatalog.FrostWolf, "wolf, front", false, false, false),
        (WorldActorCatalog.FrostWolf, "wolf, behind", false, true, false),
        (132, "gnoll, front", false, false, false),
        (132, "gnoll, behind", false, true, false),
        (WorldActorCatalog.FrostWolf, "wolf, front", false, false, true),
        (WorldActorCatalog.FrostWolf, "wolf, behind", false, true, true),
        (132, "gnoll, front", false, false, true),
        (132, "gnoll, behind", false, true, true),
    ];

    private static readonly (ushort Rig, string Label, bool Boss, bool Behind, bool Black)[] s_second =
    [
        (0, "hero, front", false, false, false),
        (0, "hero, behind", false, true, false),
        (WorldActorCatalog.WildSlime, "slime, front", false, false, false),
        (WorldActorCatalog.WildSlime, "slime, behind", false, true, false),
        (WorldActorCatalog.AshWraith, "wraith, front", false, false, false),
        (WorldActorCatalog.AshWraith, "wraith, behind", false, true, false),
        (LandBosses.ElderRootwarden, "boss, front", true, false, false),
        (LandBosses.ElderRootwarden, "boss, behind", true, true, false),
    ];

    public void Draw(SheetSurface surface)
    {
        Page(surface, s_first, "anim_hurt.bmp");
        Page(surface, s_second, "anim_hurt_2.bmp");
    }

    private static void Page(SheetSurface surface, (ushort Rig, string Label, bool Boss, bool Behind, bool Black)[] shown, string file)
    {
        MotionGrid.Row[] rows = new MotionGrid.Row[shown.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = new MotionGrid.Row(shown[i].Label, shown[i].Black);
        }

        MotionGrid.Page(
            surface,
            "HURT: HIT AT 0 MS, FACING WEST; FRONT = ATTACKER WEST, BEHIND = ATTACKER EAST",
            file,
            col => string.Create(CultureInfo.InvariantCulture, $"{col * 40} ms"),
            rows,
            (batch, foot, row, col) =>
            {
                (ushort id, _, bool boss, bool behind, _) = shown[row];
                if (!AnimationGrid.TryRig(surface.Art, id, out CompiledVectorRig rig))
                {
                    return;
                }

                float age = col * Step;
                float flash = age < HurtWindow.Seconds ? Math.Clamp((HurtWindow.Seconds - age) / HurtWindow.Seconds, 0f, 0.8f) : 0f;
                MotionGrid.Figure figure = Played(rig, id != 0, boss ? 0.4f : 1f, behind, age);
                MotionGrid.Draw(surface, in figure, foot, flash);
            });
    }

    private static MotionGrid.Figure Played(CompiledVectorRig rig, bool shoved, float amplitude, bool behind, float age)
    {
        FigureAnimator motion = new();
        FigureFrame frame = default;
        for (float time = -0.2f; time <= age + (Tick * 0.5f); time += Tick)
        {
            float left = time >= 0f ? MathF.Max(0f, HurtWindow.Seconds - time) : 0f;
            frame = motion.Pose(new FigureMoment(1UL, rig, "idle", 0.3f, false, Vector2.Zero, time + 1f)
            {
                Facing = -Vector2.UnitX,
                Feel = ImpactFeelOptions.Default,
                HitFlash = left,
                HurtAmplitude = amplitude,
                BlowAway = behind ? -Vector2.UnitX : Vector2.UnitX,
                Shoves = shoved,
            });
        }

        return new MotionGrid.Figure(rig, Direction8.West, frame.Clip, frame.Time, frame.Layers)
        {
            Normalized = frame.Normalized,
            Shove = frame.Shove,
            Squash = frame.Squash,
        };
    }
}
