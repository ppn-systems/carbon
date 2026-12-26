// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Graphics.Batching;
using Carbon.Contracts.Entities;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>A timeline page of attacks: one row per attack, sampled through its phases, with its telegraph and impact effect.</summary>
internal sealed class AttackPhaseSheet(AttackRow[] rows, AttackTimeline timeline, string title, string file) : IShowcaseSheet
{
    public void Draw(SheetSurface surface)
    {
        surface.Clear(SheetColours.Page);
        surface.Geometry.Begin(surface.Screen);
        this.DrawBacks(surface);
        for (int row = 0; row < rows.Length; row++)
        {
            this.DrawRow(surface, row);
        }

        surface.Geometry.End();
        AttackImpacts.Draw(surface, rows, in timeline, additivePass: false);
        AttackImpacts.Draw(surface, rows, in timeline, additivePass: true);
        this.DrawLabels(surface);
        surface.Save(file);
    }

    private void DrawBacks(SheetSurface surface)
    {
        for (int row = 0; row < rows.Length; row++)
        {
            for (int col = 0; col < AttackTimeline.Samples.Length; col++)
            {
                RectangleF cell = new(AttackTimeline.ColumnX(col) - 70f, timeline.FootY(row) - timeline.RowHeight + 12f, 140f,
                    timeline.RowHeight - 4f);
                surface.Geometry.FillRectangle(cell, SheetColours.Cell);
            }
        }
    }

    private void DrawRow(SheetSurface surface, int row)
    {
        AttackRow attack = rows[row];
        if (!surface.Art.TryGetMonster(attack.ArchetypeId, out CompiledVectorRig? rig))
        {
            return;
        }

        string clip = MonsterAttackAnimator.ResolveClip(rig, attack.Kind);
        AttackPhaseMarks marks = rig.TryGetAnimation(clip, out CompiledVectorAnimation? anim) ? anim.PhaseMarks : AttackPhaseMarks.Default;
        float worldToSheet = timeline.RigHeight / MathF.Max(1f, rig.WorldHeight);

        // Clamped so neighbouring cells stay readable.
        float radius = MathF.Min(40f * timeline.RowHeight / 68f, attack.Radius * worldToSheet);
        for (int col = 0; col < AttackTimeline.Samples.Length; col++)
        {
            (AttackPhase phase, float progress, _) = AttackTimeline.Samples[col];
            Vector2 foot = new(AttackTimeline.ColumnX(col), timeline.FootY(row));
            Vector2 target = attack.Kind == AttackKind.Projectile
                ? foot + new Vector2(62f, -4f)
                : foot + new Vector2(MathF.Min(46f, radius + 10f), 0f);
            float seconds = phase == AttackPhase.Windup ? 0.6f : 0.3f; // typical phase lengths, so the strike flash and the warning rim show
            AttackPhaseView view = new(attack.Kind, phase, progress, target, Vector2.UnitX, radius, attack.HalfAngleDeg * (MathF.PI / 180f),
                attack.Shape, PhaseSeconds: seconds, StrikeSeconds: phase == AttackPhase.Active ? progress * seconds : null);
            AttackTelegraphRenderer.Draw(surface.Geometry, foot, view, 0.2f + (col * 0.37f));
            surface.Geometry.FillCircle(foot, 9f, new ColorRgba(0, 0, 0, 90), 14);
            VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.East, clip,
                MonsterAttackAnimator.ToClipTime(phase, progress, in marks), isNormalized: true, targetHeightOverride: timeline.RigHeight);
        }
    }

    private void DrawLabels(SheetSurface surface)
    {
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label(title, new Vector2(24f, 18f), SheetColours.Gold, 1.2f);
        for (int col = 0; col < AttackTimeline.Samples.Length; col++)
        {
            Vector2 at = new(AttackTimeline.ColumnX(col) - 44f, 62f);
            surface.Label(AttackTimeline.Samples[col].Label, at, SheetColours.Cyan, 0.85f);
        }

        for (int row = 0; row < rows.Length; row++)
        {
            AttackRow attack = rows[row];
            string clip = surface.Art.TryGetMonster(attack.ArchetypeId, out CompiledVectorRig? rig)
                ? MonsterAttackAnimator.ResolveClip(rig, attack.Kind)
                : "-";
            float y = timeline.FirstRowY + (row * timeline.RowHeight) + 10f;
            surface.Label(attack.Label, new Vector2(16f, y), SheetColours.White, 0.9f);
            surface.Label($"clip: {clip}", new Vector2(16f, y + 20f), SheetColours.Gold, 0.8f);
        }

        surface.Sprites.End();
    }
}
