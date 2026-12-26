// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Combat;
using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary><c>anim_hurt.bmp</c>: the recoil of each rig at equal time steps after a hit.</summary>
internal sealed class HurtSheet : IShowcaseSheet
{
    // (rig id or 0 for the hero, label, boss): rig ids are the catalog.cvg.json monster ids.
    private static readonly (ushort RigId, string Label, bool Boss)[] s_hurtRows =
    [
        (WorldActorCatalog.WildSlime, "Wild Slime", false),
        (WorldActorCatalog.FrostWolf, "Frost Wolf", false),
        (WorldActorCatalog.RockGolem, "Rock Golem", false),
        (WorldActorCatalog.AshWraith, "Ash Wraith", false),
        (LandBosses.ElderRootwarden, "Rootwarden (boss)", true),
        (0, "Hero", false),
    ];

    private static float Age(int col) => col * 0.025f;

    public void Draw(SheetSurface surface)
    {
        AnimationGrid.Begin(surface, s_hurtRows.Length);
        for (int row = 0; row < s_hurtRows.Length; row++)
        {
            (ushort rigId, _, bool boss) = s_hurtRows[row];
            if (!AnimationGrid.TryRig(surface.Art, rigId, out CompiledVectorRig? rig))
            {
                continue;
            }

            for (int col = 0; col < AnimationGrid.Columns; col++)
            {
                float age = Age(col);
                float flash = age < HurtWindow.Seconds
                    ? Math.Clamp((HurtWindow.Seconds - age) / HurtWindow.Seconds, 0f, 0.8f) : 0f;
                Vector2 foot = AnimationGrid.CellFoot(row, col);
                Vector2 facing = -Vector2.UnitX;
                Vector2 offset = Vector2.Zero;
                Vector2? squash = null;
                if (rigId != 0)
                {
                    // Same composition as WorldActorRenderer.DrawRemoteEntity: push along -facing, squash, bosses at 40 %.
                    (float distance, Vector2 scale) = MonsterHurtPose.Sample(age, boss ? 0.4f : 1f);
                    offset = -facing * distance;
                    squash = scale;
                }

                surface.Geometry.FillCircle(foot + new Vector2(1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                // The additive hurt layer, as WorldActorRenderer composes it for monsters and players.
                float hurtWeight = MonsterHurtPose.Weight(age) * (boss ? 0.4f : 1f);
                float hitRemaining = age < 0f ? 0f : MathF.Max(0f, HurtWindow.Seconds - age);
                RigPoseLayers layers = new() { HurtWeight = hurtWeight, HitRemaining = hitRemaining };
                VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot + offset, Direction8.West, "idle", 0.3f, isNormalized: false,
                    targetHeightOverride: AnimationGrid.RigHeight, hitFlash: flash, extraStretch: squash, layers: layers);
            }
        }

        surface.Geometry.End();
        AnimationGrid.End(surface, "HURT: HIT AT 0 MS, ATTACKER TO THE LEFT", s_hurtRows.Length, row => s_hurtRows[row].Label,
            col => string.Create(CultureInfo.InvariantCulture, $"{Age(col) * 1000f:0} ms"), "anim_hurt.bmp");
    }
}
