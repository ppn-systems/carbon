// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary>A death over its whole duration, one row per style; the boss page shows a boss's.</summary>
internal sealed class DeathSheet : IShowcaseSheet
{
    private static readonly (ushort RigId, string Label, bool ReduceMotion, bool Low)[] s_styleDeathRows =
    [
        (WorldActorCatalog.WildSlime, "Wild Slime\nSplat", false, false),
        (WorldActorCatalog.FrostWolf, "Frost Wolf\nCollapse", false, false),
        (WorldActorCatalog.RockGolem, "Rock Golem\nTopple", false, false),
        (WorldActorCatalog.AshWraith, "Ash Wraith\nDissolve", false, false),
        (WorldActorCatalog.FrostWolf, "Frost Wolf\nReduce Motion", true, false),
        (WorldActorCatalog.FrostWolf, "Frost Wolf\nLow", false, true),
    ];

    private static readonly (ushort RigId, string Label, bool ReduceMotion, bool Low)[] s_bossDeathRows =
    [
        (LandBosses.ElderRootwarden, "Rootwarden", false, false),
        (LandBosses.ElderRootwarden, "Rootwarden\nReduce Motion", true, false),
        (LandBosses.ElderRootwarden, "Rootwarden\nLow", false, true),
    ];

    // Seconds since death of each column: an ordinary death, and a boss's.
    private static readonly float[] s_deathAges = [0f, 0.05f, 0.14f, 0.23f, 0.33f, 0.7f, 0.8f, 0.86f];
    private static readonly float[] s_bossDeathAges = [0f, 0.12f, 0.42f, 0.9f, 1.25f, 1.7f, 2.3f, 2.5f];

    private readonly (ushort RigId, string Label, bool ReduceMotion, bool Low)[] _rows;
    private readonly float[] _ages;
    private readonly MonsterRank _rank;
    private readonly string _title;
    private readonly string _file;

    private DeathSheet((ushort, string, bool, bool)[] rows, float[] ages, MonsterRank rank, string title, string file)
    {
        _rows = rows;
        _ages = ages;
        _rank = rank;
        _title = title;
        _file = file;
    }

    /// <summary>Creates <c>anim_death.bmp</c>: one row per death style, then Reduce Motion and Low.</summary>
    public static DeathSheet Styles() =>
        new(s_styleDeathRows, s_deathAges, MonsterRank.Normal, "DEATH: KILLED AT 0 MS, BLOW FROM THE LEFT", "anim_death.bmp");

    /// <summary>Creates <c>anim_death_boss.bmp</c>.</summary>
    public static DeathSheet Boss() =>
        new(s_bossDeathRows, s_bossDeathAges, MonsterRank.Boss, "BOSS DEATH: KILLED AT 0 MS, BLOW FROM THE LEFT", "anim_death_boss.bmp");

    public void Draw(SheetSurface surface)
    {
        AnimationGrid.Begin(surface, _rows.Length);
        DeathCellPainter cells = new();
        JumpDustVfx dust = new();
        for (int row = 0; row < _rows.Length; row++)
        {
            (ushort rigId, _, bool reduceMotion, bool low) = _rows[row];
            if (!surface.Art.TryGetMonster(rigId, out CompiledVectorRig? rig))
            {
                continue;
            }

            MonsterDeathTimeline timeline = MonsterDeathTimeline.For(_rank, low);
            for (int col = 0; col < AnimationGrid.Columns; col++)
            {
                float t = _ages[col];
                Vector2 foot = AnimationGrid.CellFoot(row, col);
                MonsterDeathFrame frame = MonsterDeathPose.Sample(t, rig.DeathStyle, in timeline, reduceMotion);
                if (frame.Opacity >= 0.5f)
                {
                    surface.Geometry.FillCircle(foot + new Vector2(frame.Push + 1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                }

                cells.BeginFrame();
                if (frame.Opacity > 0f)
                {
                    DyingMonsterPresenter.DrawBody(surface.Geometry, rig, surface.Art, foot, Vector2.UnitX, Vector2.UnitX, AnimationGrid.RigHeight,
                        new FallenPose("idle", 0.3f, false), in frame,
                        t < timeline.LandSeconds ? RigOverlay.HostileEyes : RigOverlay.Still);
                }

                if (!reduceMotion)
                {
                    cells.Draw(surface.Geometry, in timeline, t, foot + new Vector2(frame.Push, 0f), 9f, AnimationGrid.RigHeight, false,
                        rig.ImpactMaterial, rigId);
                    if (rig.DeathStyle != MonsterDeathStyle.Dissolve && t >= timeline.LandSeconds && t < timeline.LandSeconds + 0.25f)
                    {
                        dust.Update(1f);
                        dust.SpawnLanding(foot + new Vector2(frame.Push, 0f), 9f, 0.6f, false);
                        dust.Update(t - timeline.LandSeconds + 0.02f);
                        dust.Draw(surface.Geometry);
                        dust.Update(1f);
                    }
                }
            }
        }

        surface.Geometry.End();
        AnimationGrid.End(surface, _title, _rows.Length,
            row => _rows[row].Label,
            col => string.Create(CultureInfo.InvariantCulture, $"{_ages[col] * 1000f:0} ms"), _file);
    }
}
