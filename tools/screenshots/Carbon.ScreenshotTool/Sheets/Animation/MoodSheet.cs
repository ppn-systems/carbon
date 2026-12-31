// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Animation.Directions;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary>
/// <c>anim_mood_notice.bmp</c>, <c>anim_mood_give_up.bmp</c> and <c>anim_mood_weary.bmp</c>: each build's monster as it
/// notices somebody, gives up and is weary (prompt 340, D6), read from what is seen as the world reads it.
/// </summary>
internal sealed class MoodSheet : IShowcaseSheet
{
    private const float Tick = 1f / 120f;

    // A monster of each build, then the wolf again in solid black.
    private static readonly (ushort Rig, string Label)[] s_monsters =
    [
        (132, "person"),
        (WorldActorCatalog.RockGolem, "giant"),
        (WorldActorCatalog.FrostWolf, "beast"),
        (110, "crawler"),
        (128, "flyer"),
        (112, "swimmer"),
        (WorldActorCatalog.WildSlime, "ooze"),
        (WorldActorCatalog.FrostWolf, "beast, black"),
    ];

    private enum Story
    {
        Notice,
        GiveUp,
        Weary,
    }

    public void Draw(SheetSurface surface)
    {
        Page(surface, Story.Notice, "anim_mood_notice.bmp", "NOTICE: STANDS, THEN SETS OFF AFTER SOMEBODY TO THE EAST",
            col => string.Create(CultureInfo.InvariantCulture, $"{col * 50} ms"));
        Page(surface, Story.GiveUp, "anim_mood_give_up.bmp", "GIVE UP: HUNTED EAST, NOW WALKS HOME WEST",
            col => col == 0 ? "hunting" : string.Create(CultureInfo.InvariantCulture, $"{(col - 1) * 110} ms"));
        Page(surface, Story.Weary, "anim_mood_weary.bmp", "WEARY (RIGHT OF EACH PAIR): STANDING, THEN THREE MOMENTS OF THE WALK",
            col => (col % 2) == 0 ? "fresh" : "weary");
    }

    private static void Page(SheetSurface surface, Story story, string file, string title, Func<int, string> moment)
    {
        MotionGrid.Row[] rows = new MotionGrid.Row[s_monsters.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = new MotionGrid.Row(s_monsters[i].Label, i == rows.Length - 1);
        }

        MotionGrid.Page(surface, title, file, moment, rows, (batch, foot, row, col) =>
        {
            if (AnimationGrid.TryRig(surface.Art, s_monsters[row].Rig, out CompiledVectorRig rig))
            {
                MotionGrid.Figure figure = Played(rig, s_monsters[row].Rig, story, col);
                MotionGrid.Draw(surface, in figure, foot);
            }
        });
    }

    private static MotionGrid.Figure Played(CompiledVectorRig rig, ushort id, Story story, int col)
    {
        FigureAnimator motion = new();
        float speed = 0f;
        foreach (Carbon.Creatures.Definitions.MonsterDefinition monster in MotionFigures.Monsters.Definitions)
        {
            speed = monster.ArchetypeId == id ? monster.Stats.Speed : speed;
        }

        Gait gait = motion.GaitOf(MotionFigures.Monsters, id, AnimationGrid.RigHeight);
        float until = story switch
        {
            Story.Notice => col * 0.05f,
            Story.GiveUp => col == 0 ? -0.1f : 0.5f + ((col - 1) * 0.11f),
            Story.Weary => 1.5f + (col < 2 ? 0f : ((col / 2) - 1) * 0.17f),
            _ => throw new ArgumentOutOfRangeException(nameof(story)),
        };
        bool weary = story == Story.Weary && (col % 2) == 1;
        Vector2 velocity = Vector2.Zero;
        FigureFrame frame = default;
        for (float time = -2f; time <= until + (Tick * 0.5f); time += Tick)
        {
            velocity = story switch
            {
                Story.Notice => time > 0f ? new Vector2(speed, 0f) : Vector2.Zero,
                Story.GiveUp => time > 0f ? new Vector2(-speed * 0.6f, 0f) : new Vector2(speed, 0f),
                Story.Weary => col < 2 ? Vector2.Zero : new Vector2(speed * 0.6f, 0f),
                _ => Vector2.Zero,
            };
            bool moving = velocity != Vector2.Zero;
            frame = motion.Pose(new FigureMoment(1UL, rig, moving ? "walk" : "idle", time + 2f, false, velocity, time + 2f)
            {
                Facing = velocity.X < 0f ? -Vector2.UnitX : Vector2.UnitX,
                Gait = gait,
                Feel = ImpactFeelOptions.Default,
                OnFoot = true,
                Seen = new Sighting(new Vector2(200f, 0f), weary ? 0.2f : 1f, false, false),
            });
        }

        return new MotionGrid.Figure(rig, velocity.X < 0f ? Direction8.West : Direction8.East, frame.Clip, frame.Time, frame.Layers)
        {
            Normalized = frame.Normalized,
        };
    }
}
