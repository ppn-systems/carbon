// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.States;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The shipped impact sprite (visualVfxId) on the Active and Recovery columns of a timeline, placed where the client spawns it:
/// at the locked target for a spell or leap, at the feet for a slam, just ahead of the attacker otherwise.
/// </summary>
internal static class AttackImpacts
{
    public static void Draw(SheetSurface surface, ReadOnlySpan<AttackRow> rows, bool additivePass)
    {
        if (!Shows(rows))
        {
            return;
        }

        surface.Sprites.Begin(DepthSortMode.Immediate, additivePass ? BlendState.Additive : BlendState.NonPremultiplied,
            transformMatrix: surface.Screen);
        for (int row = 0; row < rows.Length; row++)
        {
            AttackRow attack = rows[row];
            if (attack.Impact is not VfxClipId id || !surface.Vfx.TryLoad(id, pixelArt: false, out SpriteVfxLibrary.LoadedClip? clip) ||
                clip.DefaultAdditive != additivePass || !surface.Art.TryGetMonster(attack.ArchetypeId, out CompiledVectorRig? rig))
            {
                continue;
            }

            float radius = SheetRadius(in attack, rig);
            for (int col = 0; col < AttackTimeline.Samples.Length; col++)
            {
                (AttackPhase phase, float progress, _) = AttackTimeline.Samples[col];
                if (phase is not (AttackPhase.Active or AttackPhase.Recovery))
                {
                    continue;
                }

                Vector2 foot = new(AttackTimeline.ColumnX(col), AttackTimeline.FootY(row));
                Vector2 at = attack.Way switch
                {
                    BlowWay.Spell or BlowWay.Leap => foot + new Vector2(MathF.Min(46f, radius + 10f), 0f),
                    BlowWay.Shot => foot + new Vector2(22f, -AttackTimeline.RigHeight * 0.5f),
                    BlowWay.Slam => foot,
                    BlowWay.Swing or _ => foot + new Vector2(26f, -AttackTimeline.RigHeight * 0.35f),
                };
                float life = phase == AttackPhase.Recovery ? 0.75f : 0.15f + (progress * 0.35f);
                RectangleF src = clip.Frames[Math.Clamp((int)(life * clip.Frames.Length), 0, clip.Frames.Length - 1)];
                float size = Math.Clamp(radius * 2.2f, 36f, 74f);
                float scale = size / MathF.Max(1f, src.Width);
                surface.Sprites.Draw(clip.Texture, at, src, ColorRgba.White, 0f, clip.Origin, new Vector2(scale, scale), 0f);
            }
        }

        surface.Sprites.End();
    }

    /// <summary>Gets the radius of the zone on the sheet, clamped so that neighbouring cells stay readable.</summary>
    public static float SheetRadius(in AttackRow attack, CompiledVectorRig rig) =>
        MathF.Min(44f, attack.Radius * (AttackTimeline.RigHeight / MathF.Max(1f, rig.WorldHeight)));

    private static bool Shows(ReadOnlySpan<AttackRow> rows)
    {
        foreach (ref readonly AttackRow row in rows)
        {
            if (row.Impact is not null)
            {
                return true;
            }
        }

        return false;
    }
}
