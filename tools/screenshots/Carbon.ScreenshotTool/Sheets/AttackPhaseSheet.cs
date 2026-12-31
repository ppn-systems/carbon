// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// Timeline pages of attacks: one row per way a monster strikes, sampled through its phases, with its telegraph. In ink
/// every figure and zone is drawn white on black, so that shape alone tells the ways apart.
/// </summary>
internal sealed class AttackPhaseSheet(string[] ids, string title, string file, bool ink = false) : IShowcaseSheet
{
    public void Draw(SheetSurface surface)
    {
        AttackRow[] rows = AttackLineups.Of(ids);
        for (int page = 0; page * AttackTimeline.RowsPerPage < rows.Length; page++)
        {
            int first = page * AttackTimeline.RowsPerPage;
            this.DrawPage(surface, rows.AsSpan(first, Math.Min(AttackTimeline.RowsPerPage, rows.Length - first)), page);
        }
    }

    private void DrawPage(SheetSurface surface, ReadOnlySpan<AttackRow> rows, int page)
    {
        if (ink)
        {
            surface.Clear(SheetColours.Black);
        }
        else
        {
            surface.Clear(SheetColours.Page);
        }

        surface.Geometry.Begin(surface.Screen);
        this.DrawBacks(surface, rows.Length);
        for (int row = 0; row < rows.Length; row++)
        {
            this.DrawRow(surface, in rows[row], row);
        }

        surface.Geometry.End();
        if (!ink)
        {
            AttackImpacts.Draw(surface, rows, additivePass: false);
            AttackImpacts.Draw(surface, rows, additivePass: true);
        }

        this.DrawLabels(surface, rows, page);
        surface.Save($"{file}_{page + 1}.bmp");
    }

    private void DrawBacks(SheetSurface surface, int rows)
    {
        if (ink)
        {
            return;
        }

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < AttackTimeline.Samples.Length; col++)
            {
                RectangleF cell = new(AttackTimeline.ColumnX(col) - 70f, AttackTimeline.FootY(row) - 62f, 140f,
                    AttackTimeline.RowHeight - 4f);
                surface.Geometry.FillRectangle(cell, SheetColours.Cell);
            }
        }
    }

    private void DrawRow(SheetSurface surface, in AttackRow attack, int row)
    {
        if (!surface.Art.TryGetMonster(attack.ArchetypeId, out CompiledVectorRig? rig))
        {
            return;
        }

        string clip = MonsterAttackAnimator.ResolveClip(rig, attack.Way);
        AttackPhaseMarks marks = rig.TryGetAnimation(clip, out CompiledVectorAnimation? anim) ? anim.PhaseMarks : AttackPhaseMarks.Default;
        float radius = AttackImpacts.SheetRadius(in attack, rig);
        for (int col = 0; col < AttackTimeline.Samples.Length; col++)
        {
            (AttackPhase phase, float progress, _) = AttackTimeline.Samples[col];
            Vector2 foot = new(AttackTimeline.ColumnX(col), AttackTimeline.FootY(row));
            Vector2 target = attack.Kind == AttackKind.Projectile
                ? foot + new Vector2(62f, -4f)
                : foot + new Vector2(MathF.Min(46f, radius + 10f), 0f);
            float seconds = phase == AttackPhase.Windup ? 0.6f : 0.3f; // typical phase lengths, so the strike flash and the warning rim show
            AttackPhaseView view = new(attack.Kind, phase, progress, target, Vector2.UnitX, radius, attack.HalfAngle,
                attack.Shape, (byte)(attack.Impact ?? default), PhaseSeconds: seconds, StrikeSeconds: phase == AttackPhase.Active ? progress * seconds : null);
            AttackTelegraphRenderer.Draw(surface.Geometry, foot, view, 0.2f + (col * 0.37f), ink ? SheetColours.White : null);
            if (!ink)
            {
                surface.Geometry.FillCircle(foot, 9f, new ColorRgba(0, 0, 0, 90), 14);
            }

            if (!ink)
            {
                StrikeBurstRenderer.DrawGround(surface.Geometry, foot, view, reduceMotion: false);
            }

            VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.East, clip,
                MonsterAttackAnimator.ToClipTime(phase, progress, in marks), isNormalized: true,
                targetHeightOverride: AttackTimeline.RigHeight, hitFlash: ink ? 1f : 0f);
            if (!ink)
            {
                StrikeBurstRenderer.DrawHands(surface.Geometry, foot, AttackTimeline.RigHeight, view, MonsterAttackAnimator.DrawsBow(rig), reduceMotion: false);
            }
        }
    }

    private void DrawLabels(SheetSurface surface, ReadOnlySpan<AttackRow> rows, int page)
    {
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label($"{title} ({page + 1})", new Vector2(24f, 18f), SheetColours.Gold, 1.2f);
        for (int col = 0; col < AttackTimeline.Samples.Length; col++)
        {
            Vector2 at = new(AttackTimeline.ColumnX(col) - 44f, 52f);
            surface.Label(AttackTimeline.Samples[col].Label, at, SheetColours.Cyan, 0.85f);
        }

        for (int row = 0; row < rows.Length; row++)
        {
            AttackRow attack = rows[row];
            string clip = surface.Art.TryGetMonster(attack.ArchetypeId, out CompiledVectorRig? rig)
                ? MonsterAttackAnimator.ResolveClip(rig, attack.Way)
                : "-";
            float y = AttackTimeline.FirstRowY + (row * AttackTimeline.RowHeight) + 36f;
            surface.Label(attack.Label, new Vector2(16f, y), SheetColours.White, 0.8f);
            surface.Label($"clip: {clip}", new Vector2(16f, y + 20f), SheetColours.Gold, 0.8f);
        }

        surface.Sprites.End();
    }
}
