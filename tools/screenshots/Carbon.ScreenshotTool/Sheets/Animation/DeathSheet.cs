// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary>
/// A death over its whole duration (prompt 340, D9), struck from the front and from behind: the ordinary ones, the same in
/// solid black with Reduce Motion and Low, and a boss's.
/// </summary>
internal sealed class DeathSheet : IShowcaseSheet
{
    // Seconds since death of each column: an ordinary death, and a boss's.
    private static readonly float[] s_deathAges = [0f, 0.08f, 0.11f, 0.14f, 0.17f, 0.2f, 0.23f, 0.7f];
    private static readonly float[] s_bossDeathAges = [0f, 0.9f, 1f, 1.08f, 1.15f, 1.2f, 1.25f, 1.7f];

    private readonly Fallen[] _rows;
    private readonly float[] _ages;
    private readonly MonsterRank _rank;
    private readonly string _title;
    private readonly string _file;

    private DeathSheet(Fallen[] rows, float[] ages, MonsterRank rank, string title, string file)
    {
        _rows = rows;
        _ages = ages;
        _rank = rank;
        _title = title;
        _file = file;
    }

    /// <summary>Creates <c>anim_death.bmp</c>: the ordinary deaths.</summary>
    public static DeathSheet Styles() => new(
        [
            new(WorldActorCatalog.FrostWolf, "wolf, front"),
            new(WorldActorCatalog.FrostWolf, "wolf, behind", Behind: true),
            new(132, "gnoll, front"),
            new(132, "gnoll, behind", Behind: true),
            new(WorldActorCatalog.RockGolem, "golem, front"),
            new(WorldActorCatalog.RockGolem, "golem, behind", Behind: true),
            new(WorldActorCatalog.WildSlime, "slime, splat"),
            new(WorldActorCatalog.AshWraith, "wraith, dissolve"),
        ],
        s_deathAges, MonsterRank.Normal, "DEATH: KILLED AT 0 MS, FACING WEST; FRONT = BLOW FROM THE WEST", "anim_death.bmp");

    /// <summary>Creates <c>anim_death_black.bmp</c>.</summary>
    public static DeathSheet Black() => new(
        [
            new(WorldActorCatalog.FrostWolf, "wolf, front", Black: true),
            new(WorldActorCatalog.FrostWolf, "wolf, behind", Behind: true, Black: true),
            new(132, "gnoll, front", Black: true),
            new(132, "gnoll, behind", Behind: true, Black: true),
            new(WorldActorCatalog.RockGolem, "golem, front", Black: true),
            new(WorldActorCatalog.RockGolem, "golem, behind", Behind: true, Black: true),
            new(WorldActorCatalog.FrostWolf, "Reduce Motion", ReduceMotion: true),
            new(WorldActorCatalog.FrostWolf, "Low", Low: true),
        ],
        s_deathAges, MonsterRank.Normal, "DEATH IN BLACK, THEN REDUCE MOTION AND LOW", "anim_death_black.bmp");

    /// <summary>Creates <c>anim_death_boss.bmp</c>.</summary>
    public static DeathSheet Boss() => new(
        [
            new(LandBosses.ElderRootwarden, "front"),
            new(LandBosses.ElderRootwarden, "behind", Behind: true),
            new(LandBosses.ElderRootwarden, "front", Black: true),
            new(LandBosses.ElderRootwarden, "behind", Behind: true, Black: true),
            new(LandBosses.ElderRootwarden, "Reduce Motion", ReduceMotion: true),
            new(LandBosses.ElderRootwarden, "Low", Low: true),
        ],
        s_bossDeathAges, MonsterRank.Boss, "BOSS DEATH: KILLED AT 0 MS", "anim_death_boss.bmp");

    public void Draw(SheetSurface surface)
    {
        MotionGrid.Row[] rows = new MotionGrid.Row[_rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = new MotionGrid.Row(_rows[i].Label, _rows[i].Black);
        }

        MotionGrid.Page(
            surface,
            _title,
            _file,
            col => string.Create(CultureInfo.InvariantCulture, $"{_ages[col] * 1000f:0} ms"),
            rows,
            (batch, foot, row, col) =>
            {
                Fallen fallen = _rows[row];
                if (!surface.Art.TryGetMonster(fallen.Rig, out CompiledVectorRig? rig))
                {
                    return;
                }

                float t = _ages[col];
                MonsterDeathTimeline timeline = MonsterDeathTimeline.For(_rank, fallen.Low);
                MonsterDeathFrame frame = MonsterDeathPose.Sample(t, rig.DeathStyle, in timeline, fallen.ReduceMotion);
                if (frame.Opacity > 0f)
                {
                    Vector2 blow = fallen.Behind ? -Vector2.UnitX : Vector2.UnitX;
                    DyingMonsterPresenter.DrawBody(batch, rig, surface.Art, foot, -Vector2.UnitX, blow, AnimationGrid.RigHeight,
                        new FallenPose("idle", 0.3f, false), in frame,
                        t < timeline.LandSeconds ? RigOverlay.HostileEyes : RigOverlay.Still);
                }
            });
    }

    private readonly record struct Fallen(
        ushort Rig, string Label, bool Behind = false, bool Black = false, bool ReduceMotion = false, bool Low = false);
}
